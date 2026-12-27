import { Component, OnInit, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

interface MenuItem { id:number; categoryId:number; name:string; description:string; price:number; isCateringPackage:boolean; minGuests:number; dietaryTags:string; }
interface CartLine { item:MenuItem; quantity:number; }

@Component({ selector:'app-root', standalone:true, imports:[CommonModule, FormsModule], templateUrl:'./app.html', styleUrl:'./app.css' })
export class App implements OnInit {
  // Local dev talks to dotnet run; deployed PWA talks to Render. Update the Render URL after first deploy.
  private api = location.hostname === 'localhost' ? 'http://localhost:5000/api' : 'https://foodorder-api-um2q.onrender.com/api';
  items = signal<MenuItem[]>([]);
  cart = signal<CartLine[]>([]);
  mode = signal<'restaurant'|'catering'>('restaurant');
  name=''; phone=''; fulfilment='Pickup'; address=''; notes='';
  scheduledFor=''; guestCount=20;
  message = signal('');
  adminToken = signal(localStorage.getItem('adminToken') ?? '');
  adminUser='admin'; adminPass=''; adminOrders = signal<any[]>([]);
  newItem = { name:'', description:'', price:9.99, categoryId:1, isCateringPackage:false, minGuests:0, dietaryTags:'' };
  total = computed(()=> this.cart().reduce((s,l)=>s+l.item.price*l.quantity,0));
  constructor(private http:HttpClient) {}
  ngOnInit(){ this.http.get<any>(`${this.api}/menu`).subscribe({ next:r=>this.items.set(r.items), error:()=>this.message.set('API not reachable. Start dotnet run first (http://localhost:5000).') }); }
  visibleItems(){ return this.items().filter(i=> this.mode()==='catering' ? i.isCateringPackage : !i.isCateringPackage); }
  add(item:MenuItem){ const qty = item.isCateringPackage ? this.guestCount : 1; this.cart.update(c=>{ const f=c.find(l=>l.item.id===item.id); if(f){ f.quantity = item.isCateringPackage ? qty : f.quantity+1; return [...c]; } return [...c,{item,quantity:qty}]; }); }
  remove(id:number){ this.cart.update(c=>c.filter(l=>l.item.id!==id)); }
  private authHeaders(){ return { headers:{ Authorization:`Bearer ${this.adminToken()}` } }; }
  login(){ this.http.post<any>(`${this.api}/auth/login`, {username:this.adminUser, password:this.adminPass}).subscribe({ next:r=>{ this.adminToken.set(r.token); localStorage.setItem('adminToken', r.token); this.loadAdmin(); }, error:()=>this.message.set('Admin login failed.') }); }
  loadAdmin(){ this.http.get<any[]>(`${this.api}/admin/orders`, this.authHeaders()).subscribe({ next:o=>this.adminOrders.set(o), error:()=>this.message.set('Could not load admin orders. Login again.') }); }
  setStatus(id:number, status:string){ this.http.patch(`${this.api}/admin/orders/${id}/status`, {status}, this.authHeaders()).subscribe(()=>this.loadAdmin()); }
  addMenuItem(){ this.http.post(`${this.api}/admin/items`, {...this.newItem, isAvailable:true, servesPerUnit:1}, this.authHeaders()).subscribe({ next:()=>{ this.message.set('Menu item added. Refresh to see it.'); }, error:()=>this.message.set('Add item failed.') }); }
  checkout(){
    if(!this.name || !this.phone || this.cart().length===0){ this.message.set('Enter name, phone, and add at least one item.'); return; }
    const lines=this.cart().map(l=>({menuItemId:l.item.id, quantity:l.quantity}));
    const req = this.mode()==='catering'
      ? this.http.post<any>(`${this.api}/catering/orders`, {customerName:this.name, phone:this.phone, fulfilment:this.fulfilment, address:this.address||null, scheduledFor:new Date(this.scheduledFor).toISOString(), guestCount:this.guestCount, notes:this.notes||null, lines})
      : this.http.post<any>(`${this.api}/orders`, {customerName:this.name, phone:this.phone, fulfilment:this.fulfilment, address:this.address||null, notes:this.notes||null, lines});
    req.subscribe({ next:o=>{ this.message.set(`Order placed: ${o.orderNumber}  Total $${o.total.toFixed(2)}${o.depositDue?`  Deposit due $${o.depositDue.toFixed(2)}`:''}`); this.cart.set([]); },
      error:e=>this.message.set(e?.error ?? 'Order failed. Check API is running.') });
  }
}
