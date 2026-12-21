using Godot;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using HttpClient = System.Net.Http.HttpClient;

// 只缓存当前机位与预计经过的邻块。命中反向移动时可直接复用。
internal sealed class WardCache(HttpClient http)
{
    const int W = 832, H = 464, Pixels = W * H;
    readonly Dictionary<(string,int),Task<byte[]>> window = new();
    readonly byte[] rgb = new byte[Pixels*3], flow = new byte[Pixels/2];
    ImageTexture color, motion;
    (string,int) shown;
    public string Track => shown.Item1 ?? "";
    public int Index => shown.Item2;
    public float Fraction { get; private set; }
    public int Hits { get; private set; }
    public int Misses { get; private set; }

    // 回环连接中止时只重试只读块。实时生成有状态，禁止盲目重放。
    async Task<byte[]> ReadBlock(string path)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { return await http.GetByteArrayAsync(path).ConfigureAwait(false); }
            catch (HttpRequestException e) when (e.StatusCode == null && attempt < 2)
            {
                await Task.Delay(100*(attempt+1)).ConfigureAwait(false);
            }
        }
    }

    void Request(string track, int n)
    {
        var key = (track,n);
        if (window.ContainsKey(key)) return;
        // 初始布局只有 5 个床头块、3 个桌面块、5 个门口块。
        // 本地病房帧直接异步读盘，避免与四卡推理请求争用连接。
        var file=ProjectSettings.GlobalizePath($"res://LingBot/ward/{track}{n}.bin");
        window.Add(key,System.IO.File.Exists(file) ? System.IO.File.ReadAllBytesAsync(file) : ReadBlock($"ward/{track}/{n}"));
    }

    public void Clear() => window.Clear();

    static int Block(int frame) => (frame+15)/16;

    // 轨迹是空间索引。停步、折返、快速转身都不推进播放时钟。
    public bool Update(ShaderMaterial mat, string track, float pos, float future, bool nearDesk)
    {
        int frame = Mathf.CeilToInt(pos);
        int block = Block(frame);
        Request(track,block);
        int end = Block(Mathf.CeilToInt(future));
        if (block!=end)
            for (int i=block; i!=end; )
            {
                i+=Math.Sign(end-block);
                Request(track,i);
            }
        if (nearDesk && track!="gate")
        {
            Request("desk",1);
            Request("desk",2);
            if (track=="desk")
            {
                Request("gate",2);
                Request("gate",3);
                Request("gate",4);
            }
        }
        var task = window[(track,block)];
        if (!task.IsCompleted)
        {
            Misses++;
            return false;
        }
        Hits++;
        Fraction = frame-pos;
        mat.SetShaderParameter("ward_sub",Fraction);
        if (shown == (track,frame)) return true;
        byte[] data = task.GetAwaiter().GetResult();
        int count = block==0 ? 13 : 16;
        int iFrame = block==0 ? 12 : (frame-1)%16;
        if (data.Length != count*(rgb.Length+flow.Length))
            throw new System.IO.InvalidDataException("病房机位块长度错误");
        Buffer.BlockCopy(data,iFrame*rgb.Length,rgb,0,rgb.Length);
        Buffer.BlockCopy(data,count*rgb.Length+iFrame*flow.Length,flow,0,flow.Length);
        using var image = Image.CreateFromData(W,H,false,Image.Format.Rgb8,rgb);
        using var field = Image.CreateFromData(W/2,H/2,false,Image.Format.Rg8,flow);
        if (color == null)
        {
            color = ImageTexture.CreateFromImage(image);
            motion = ImageTexture.CreateFromImage(field);
            mat.SetShaderParameter("ward_color",color);
            mat.SetShaderParameter("ward_flow",motion);
        }
        else
        {
            color.Update(image);
            motion.Update(field);
        }
        shown = (track,frame);
        return true;
    }
}
