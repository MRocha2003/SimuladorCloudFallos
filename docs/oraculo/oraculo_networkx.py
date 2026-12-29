"""Oráculo independiente con NetworkX para las 4 topologías predefinidas."""
import networkx as nx, json
def small():
    n=["API Gateway","Auth Service","Product Service","Load Balancer","User DB","Product DB","Cache Service","Storage"]
    e=[(0,1),(0,2),(1,3),(2,3),(3,4),(3,5),(2,6),(6,5),(6,7),(1,4)]
    return n,[(n[a],n[b]) for a,b in e]
def medium():
    n=["API Gateway","Auth Service","User Service","Product Service","Order Service","Payment Service","Notification Service","Search Service","Load Balancer A","Load Balancer B","User DB","Product DB","Order DB","Payment DB","Cache Redis","Message Queue","File Storage","CDN","Log Service","Monitoring"]
    e=[[0,8],[0,9],[8,1],[8,2],[9,3],[9,4],[1,10],[2,10],[3,11],[4,12],[4,5],[5,13],[1,14],[3,14],[4,15],[6,15],[7,11],[2,14],[5,17],[6,16],[7,18],[18,19],[0,19],[9,6],[8,7],[4,6],[3,7],[15,16]]
    return n,[(n[a],n[b]) for a,b in e]
def large():
    n=["API Gateway","Load Balancer Norte","Load Balancer Sur","Auth Service","User Service","Product Service","Catalog Service","Cart Service","Order Service","Payment Service","Shipping Service","Inventory Service","Pricing Service","Review Service","Recommendation Service","Search Service","Notification Service","Email Service","Promotion Service","Wishlist Service","Analytics Service","Session Cache","Product Cache","Order Queue","Event Bus","Email Queue","Payment Gateway API","Shipping Carrier API","SMS Provider API","Maps API","Auth DB","User DB","Product DB","Cart DB","Order DB","Payment DB","Shipping DB","Inventory DB","Review DB","Search Index","Promotion DB","Analytics DB","Image Storage","Invoice Storage","Backup Storage","Log Archive","Log Service","Metrics Service","Tracing Service","Alert Manager"]
    E=[("API Gateway","Load Balancer Norte"),("API Gateway","Load Balancer Sur"),("API Gateway","Auth Service")]
    E+=[("Load Balancer Norte",x) for x in ["User Service","Product Service","Catalog Service","Cart Service","Order Service","Payment Service","Shipping Service","Inventory Service","Pricing Service"]]
    E+=[("Load Balancer Sur",x) for x in ["Review Service","Recommendation Service","Search Service","Notification Service","Promotion Service","Wishlist Service","Analytics Service","Product Service"]]
    E+=[("Auth Service","Auth DB"),("Auth Service","Session Cache"),("User Service","User DB"),("User Service","Auth Service"),("Product Service","Product DB"),("Product Service","Product Cache"),("Product Service","Image Storage"),("Catalog Service","Product Service"),("Catalog Service","Search Index"),("Cart Service","Cart DB"),("Cart Service","Product Service"),("Cart Service","Pricing Service"),("Cart Service","Session Cache"),("Order Service","Order DB"),("Order Service","Cart Service"),("Order Service","Payment Service"),("Order Service","Inventory Service"),("Order Service","Shipping Service"),("Order Service","Order Queue"),("Order Service","Invoice Storage"),("Payment Service","Payment DB"),("Payment Service","Payment Gateway API"),("Shipping Service","Shipping DB"),("Shipping Service","Shipping Carrier API"),("Shipping Service","Maps API"),("Inventory Service","Inventory DB"),("Pricing Service","Promotion Service"),("Review Service","Review DB"),("Review Service","User Service"),("Recommendation Service","Analytics Service"),("Recommendation Service","Product Cache"),("Search Service","Search Index"),("Notification Service","Email Queue"),("Notification Service","SMS Provider API"),("Email Queue","Email Service"),("Promotion Service","Promotion DB"),("Wishlist Service","User Service"),("Wishlist Service","Product Service"),("Analytics Service","Analytics DB"),("Analytics Service","Event Bus"),("Order Queue","Event Bus"),("Order Queue","Notification Service"),("Order DB","Backup Storage"),("Payment DB","Backup Storage"),("Log Service","Log Archive"),("Tracing Service","Log Service"),("Metrics Service","Alert Manager"),("Alert Manager","Notification Service"),("Order Service","Log Service"),("Payment Service","Log Service"),("Auth Service","Metrics Service"),("API Gateway","Tracing Service")]
    return n,E
def complex_():
    n=["Global DNS","CDN Edge","Global API Gateway","Identity Provider","Global Config Service","Global Billing Service","Global Billing DB","Global Monitoring","Global Log Archive","Disaster Recovery Storage"]
    E=[("Global DNS","CDN Edge"),("Global DNS","Global API Gateway"),("Global API Gateway","Identity Provider"),("Global Billing Service","Global Billing DB"),("Global Monitoring","Global Log Archive"),("Global Billing DB","Disaster Recovery Storage")]
    svcs=["Auth","Account","Catalog","Order","Payment","Inventory","Shipping","Notification","Search","Report","Pricing","Audit"]
    dbs=["Account DB","Catalog DB","Order DB","Payment DB","Inventory DB","Shipping DB","Search Index","Audit DB"]
    for r in ["R1","R2","R3"]:
        N=lambda b:f"{b} ({r})"; S=lambda s:N(f"{s} Service")
        n.append(N("Load Balancer")); n+= [S(s) for s in svcs]; n+=[N(d) for d in dbs]
        n+=[N(c) for c in ["Session Cache","Catalog Cache","Rate Limiter","Order Queue","Event Stream","Object Storage","Report Storage","Log Collector","Metrics Agent"]]
        E+=[("Global API Gateway",N("Load Balancer")),(N("Load Balancer"),N("Rate Limiter")),(N("Load Balancer"),"Global Config Service")]
        E+=[(N("Load Balancer"),S(s)) for s in svcs]
        E+=[(S("Auth"),"Identity Provider"),(S("Auth"),N("Session Cache")),(S("Account"),N("Account DB")),(S("Account"),S("Auth")),(S("Catalog"),N("Catalog DB")),(S("Catalog"),N("Catalog Cache")),(S("Catalog"),N("Object Storage")),(S("Order"),N("Order DB")),(S("Order"),S("Payment")),(S("Order"),S("Inventory")),(S("Order"),S("Shipping")),(S("Order"),N("Order Queue")),(S("Order"),S("Pricing")),(S("Payment"),N("Payment DB")),(S("Payment"),"Global Billing Service"),(S("Inventory"),N("Inventory DB")),(S("Shipping"),N("Shipping DB")),(S("Notification"),N("Event Stream")),(S("Search"),N("Search Index")),(S("Search"),N("Catalog Cache")),(S("Report"),N("Report Storage")),(S("Report"),N("Order DB")),(S("Pricing"),S("Catalog")),(S("Audit"),N("Audit DB")),(N("Order Queue"),N("Event Stream")),(N("Order Queue"),S("Notification")),(N("Event Stream"),S("Audit")),(N("Order DB"),"Disaster Recovery Storage"),(N("Log Collector"),"Global Monitoring"),(N("Metrics Agent"),"Global Monitoring"),(S("Order"),N("Log Collector")),(S("Payment"),N("Log Collector")),(N("Load Balancer"),N("Metrics Agent"))]
    return n,E
origins={0:["Product DB","Load Balancer","API Gateway"],1:["Cache Redis","Monitoring","Product DB"],2:["Product DB","Session Cache","Event Bus"],3:["Identity Provider","Disaster Recovery Storage","Global Billing DB"]}
out={}
for k,f in enumerate([small,medium,large,complex_]):
    n,E=f(); G=nx.DiGraph(); G.add_nodes_from(n); G.add_edges_from(E)
    assert G.number_of_nodes()==len(n)
    ap=sorted(nx.articulation_points(G.to_undirected()))
    cas={o:sorted(nx.ancestors(G,o)) for o in origins[k]}
    out[k]={'nodes':G.number_of_nodes(),'edges':G.number_of_edges(),'spofs':ap,'cascades':cas}
    print(k,G.number_of_nodes(),G.number_of_edges(),len(ap),{o:len(v) for o,v in cas.items()})
json.dump(out,open('/home/claude/oracle/expected.json','w'),ensure_ascii=False,indent=1)
