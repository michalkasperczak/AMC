$ErrorActionPreference="Stop"
$new=(Resolve-Path "$PSScriptRoot/../..").Path
Set-Location $new
$probe="$new/pcm-probe";New-Item $probe -ItemType Directory -Force|Out-Null;$source=Get-Content 'src/AccessibleMediaController.Windows/Services/FfmpegLocalAudioWaveStream.cs' -Raw;Set-Location $probe;@'
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><OutputType>Exe</OutputType><Nullable>enable</Nullable></PropertyGroup></Project>
'@|Set-Content test.csproj -Encoding utf8
('using System.Diagnostics;'+$source.Substring($source.IndexOf('internal sealed class NetworkPcmBuffer')))|Set-Content Buffer.cs
@'
foreach(var hz in new[]{44100,96000,192000}){
 int rate=hz*8;
 byte[] data=new byte[rate*15+64];
 new Random(9).NextBytes(data);
 using var src=new Segments(data,rate);
 using var pcm=new NetworkPcmBuffer(src,data[..8192],rate,8,false);
 int n=0;
 var buf=new byte[8192];
 while (true) {
    var count=pcm.Read(buf,0,buf.Length);
    if(count==0)break;
    if(!buf.AsSpan(0,count).SequenceEqual(data.AsSpan(n,count))) throw new Exception("mismatch");
    n+=count;
    if(n<rate*5) Thread.Sleep(1);
 }
 if(n!=data.Length)throw new Exception("end");
 using var seek=new NetworkPcmBuffer(new MemoryStream(data[^64..]),[],rate,8,true);
 if(seek.Read(buf,0,8192)!=64 || !buf.AsSpan(0,64).SequenceEqual(data.AsSpan(data.Length-64)))throw new Exception("seek");
 using var pause=new NetworkPcmBuffer(new MemoryStream(data),[],rate,8,false);
 Thread.Sleep(150);
 pause.Dispose();
 if(pause.Read(buf,0,8192)!=0)throw new Exception("stop");
 Console.WriteLine($"{hz} full data + EOF, seek, stop OK");
}
class Segments(byte[] data,int rate):MemoryStream(data){
 bool first=true,delay=true;
 public override int Read(byte[] buf,int offset,int count){
    if(first){Position=8192;first=false;}
    if(delay && Position>rate*4){Thread.Sleep(300);delay=false;}
    return base.Read(buf,offset,Math.Min(12013,count));
 }
}
static class DiagnosticLog {public static void Warning(string tag,string msg)=>Console.WriteLine(tag+msg);}
'@|Set-Content Program.cs
dotnet run -p:NuGetAudit=false -c Release
