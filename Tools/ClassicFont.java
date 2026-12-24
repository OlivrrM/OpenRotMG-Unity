// Offline font and menu atlas for the user's copy of the game. No Flash code runs.
import java.awt.*;
import java.awt.font.*;
import java.awt.image.BufferedImage;
import java.io.*;
import java.nio.file.*;
import javax.imageio.ImageIO;

public final class ClassicFont {
    static final BufferedImage sheet=new BufferedImage(2048,1024,BufferedImage.TYPE_INT_ARGB);
    static final Graphics2D g=sheet.createGraphics();
    static final ByteArrayOutputStream buffer=new ByteArrayOutputStream();
    static final DataOutputStream fields=new DataOutputStream(buffer);
    static int x=810,y=2,end=2;
    static void put(int i) throws IOException { fields.writeInt(Integer.reverseBytes(i)); }
    static void fit(int w,int h) throws IOException {
        if(x+w>=2048){ y=end+3; x=y<535?810:2; }
        if(y+h>=1024) throw new IOException("UI atlas overflow at "+y);
        end=Math.max(end,y+h);
        put(x); put(2048-y-h); put(w); put(h);
    }
    static File first(File folder,String prefix) throws IOException {
        for(File f:folder.listFiles()) if(f.getName().startsWith(prefix)) return f;
        throw new IOException("Missing export "+prefix);
    }
    public static void main(String[] args)throws Exception {
        File root=new File(args[0]);
        g.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING,RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
        g.setRenderingHint(RenderingHints.KEY_FRACTIONALMETRICS,RenderingHints.VALUE_FRACTIONALMETRICS_ON);
        FontRenderContext ctx=g.getFontRenderContext();
        put(0x2012); int[] icons={30,4,9,15,33,36};
        put(icons.length);
        for(int id:icons) {
            File dir=first(new File(root,"sprites"),"DefineSprite_"+id+"_");
            BufferedImage icon=ImageIO.read(new File(dir,"1.png"));
            int w=icon.getWidth(),h=icon.getHeight();
            put(id);
            if(id==30) {put(0);put(2048-h);put(w);put(h);g.drawImage(icon,0,0,null);}
            else { fit(w,h);g.drawImage(icon,x,y,null);x+=w+3; }
        }
        g.setColor(Color.WHITE);
        int[] sizes={12,14,16,18,20,22,24,30,36};
        put(sizes.length*2-3);
        for(int weight=0;weight<2;weight++){
            Font face=Font.createFont(Font.TRUETYPE_FONT,first(new File(root,"fonts"),weight==1?"37_":"38_"));
            for(int size:sizes) {
                if(weight==0 && size>=24) continue;
                Font font=face.deriveFont(size*1.6f);
                put(size);put(weight);
                int limit=size==14?256:127;
                put(limit-32);
                for(int c=32;c<limit;c++) {
                    GlyphVector glyph=font.createGlyphVector(ctx,new char[]{(char)c});
                    Rectangle b=glyph.getPixelBounds(ctx,0,0);
                    fit(b.width,b.height); put(b.x); put(b.y);
                    put(Math.round(glyph.getGlyphMetrics(0).getAdvanceX()*64));
                    g.drawGlyphVector(glyph,x-b.x,y-b.y);
                    x+=b.width+3;
                }
            }
        }
        g.dispose();
        try(BufferedOutputStream out=new BufferedOutputStream(new FileOutputStream(args[1]))) {
            buffer.writeTo(out);
            for(int row=1023;row>=0;row--) for(int col=0;col<2048;col++){
                int argb=sheet.getRGB(col,row);
                if((argb>>>24)==0) argb=0x00ffffff;
                out.write(argb>>16);out.write(argb>>8);out.write(argb);out.write(argb>>24);
            }
        }
        System.out.println("Myriad Pro regular and bold, "+icons.length+" original screen graphics. Rows used: "+end);
    }
}
