import struct
def dbf(p):
    b=open(p,'rb').read(); n,hl,rl=struct.unpack('<IHH',b[4:12]); fs=[];o=32
    while b[o]!=13:
        fs.append((b[o:o+11].split(b'\0')[0].decode(),b[o+16]));o+=32
    out=[]
    for i in range(n):
        q=hl+i*rl+1; r={}
        for k,l in fs: r[k]=b[q:q+l].decode('utf8','replace').strip(' \0');q+=l
        out.append(r)
    return out
def shp(p):
    b=open(p,'rb').read();o=100;out=[]
    while o<len(b):
        l=struct.unpack('>I',b[o+4:o+8])[0]*2;c=o+8;t=struct.unpack('<I',b[c:c+4])[0];rings=[]
        if t in(5,15):
            np,nv=struct.unpack('<II',b[c+36:c+44]);parts=list(struct.unpack('<%dI'%np,b[c+44:c+44+4*np]))+[nv]
            v=struct.unpack('<%dd'%(2*nv),b[c+44+4*np:c+44+4*np+16*nv])
            for a,z in zip(parts,parts[1:]): rings.append([(v[2*i],v[2*i+1]) for i in range(a,z)])
        out.append(rings);o=c+l
    return out
