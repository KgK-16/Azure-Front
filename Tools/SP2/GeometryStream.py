"""Read the recorder geometry stream without a Blender dependency."""
import numpy as np
import struct

def read(path):
    with open(path,'rb') as f:
        def integer():
            return struct.unpack('<i',f.read(4))[0]
        def array(kind,width,n):
            return np.frombuffer(f.read(n*width*4),dtype=kind).reshape(n,width)
        while (pid:=integer())!=-1:
            kind=f.read(f.read(1)[0]).decode('ascii')
            mat=array('<f4',4,4).T
            count=integer()
            if not count:
                yield pid,kind,mat,None,None,None
                continue
            vertices=array('<f4',6,count)
            triangles=array('<i4',3,integer())
            runs=array('<i4',2,integer())
            yield pid,kind,mat,vertices,triangles,runs
        if f.read(1):raise ValueError('Trailing bytes')

