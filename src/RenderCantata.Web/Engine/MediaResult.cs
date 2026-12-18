using System.Diagnostics;
using System.Text.Json.Nodes;
namespace RenderCantata.Web;

internal static class MediaResult
{
    public static string Extension(string? type) => type switch
    {
        "image/png"=>"png","audio/flac"=>"flac","audio/wav"=>"wav","audio/mpeg"=>"mp3",
        "video/mp4"=>"mp4","video/webm"=>"webm",_=>throw new InvalidDataException()
    };

    public static async Task Inspect(Attempt job,string path,CancellationToken token)
    {
        if(job.MediaType=="image/png"){MediaInfo.ReadPng(job,path);return;}
        var info=new ProcessStartInfo("ffprobe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
        foreach(var arg in new[]{"-v","error","-protocol_whitelist","file","-show_entries","format=format_name:stream=codec_type,width,height","-of","json",path})
            info.ArgumentList.Add(arg);
        using var process=Process.Start(info)??throw new InvalidDataException();
        var raw=await process.StandardOutput.ReadToEndAsync(token);
        await process.WaitForExitAsync(token);
        if(process.ExitCode!=0)throw new InvalidDataException();
        var result=JsonNode.Parse(raw);
        var type=job.MediaType!.Split('/')[0];
        var stream=result?["streams"]?.AsArray().FirstOrDefault(x=>x?["codec_type"]?.ToString()==type);
        if(stream==null || result?["format"]?["format_name"]?.ToString().Split(',').Contains(Extension(job.MediaType))!=true)
            throw new InvalidDataException();
        job.Width=stream["width"]?.GetValue<int>()??0;
        job.Height=stream["height"]?.GetValue<int>()??0;
    }
}
