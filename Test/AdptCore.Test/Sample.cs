namespace CSharpV.Adpt.Core.Test;

using System.IO;
using System.Text;

internal static class Sample
{
    public static T CreateNull<T>()
        where T : class
    {
        T[] Holder = new T[1];
        return Holder[0];
    }

    public static MemoryStream ToStream(string text)
        => new(Utf8NoBom.GetBytes(text));

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
}
