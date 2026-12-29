namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.AcessoAoGoogle;

using System.Diagnostics;

using Google.Protobuf;

// Campos do protocolo OTLP de traces. O leitor exerce apenas os campos da prova.
internal sealed record SpanOtlp(
    ByteString TraceId, ByteString Id, ByteString Pai, string Nome, string Etapa, SpanOtlp.ResultadoOtlp Resultado)
{
    private const string AtributoDaEtapa = "uniplus.google.etapa";
    private const string AtributoDoCodigoHttp = "http.response.status_code";
    private const string AtributoDeCancelamento = "uniplus.google.cancelado";

    internal static IEnumerable<SpanOtlp> LerExportacao(byte[] corpo) =>
        Mensagens(ByteString.CopyFrom(corpo), 1)
            .SelectMany(static recurso => Mensagens(recurso, 2))
            .SelectMany(static escopo => Mensagens(escopo, 2))
            .Select(LerSpan);

    internal static SpanOtlp Esperado(Activity atividade) => new(
        ByteString.CopyFrom(Convert.FromHexString(atividade.TraceId.ToHexString())),
        ByteString.CopyFrom(Convert.FromHexString(atividade.SpanId.ToHexString())),
        ByteString.CopyFrom(Convert.FromHexString(atividade.ParentSpanId.ToHexString())),
        atividade.OperationName, (string)atividade.GetTagItem(AtributoDaEtapa)!,
        new ResultadoOtlp(atividade.Status, (int?)atividade.GetTagItem(AtributoDoCodigoHttp), (bool?)atividade.GetTagItem(AtributoDeCancelamento)));

    private static SpanOtlp LerSpan(ByteString span) => new(
        Campo(span, 1), Campo(span, 2), Campo(span, 4), Campo(span, 5).ToStringUtf8(),
        Campo(Atributo(span, AtributoDaEtapa), 1).ToStringUtf8(), LerResultado(span));

    private static ByteString Atributo(ByteString span, string chave)
    {
        ByteString? atributo = Mensagens(span, 9).SingleOrDefault(atributo =>
            string.Equals(Campo(atributo, 1).ToStringUtf8(), chave, StringComparison.Ordinal));

        return atributo is null ? ByteString.Empty : Campo(atributo, 2);
    }

    private static ResultadoOtlp LerResultado(ByteString span)
    {
        long? estado = LerVarint(Campo(span, 15), 3);
        long? codigo = LerVarint(Atributo(span, AtributoDoCodigoHttp), 3);
        long? cancelado = LerVarint(Atributo(span, AtributoDeCancelamento), 2);

        return new((ActivityStatusCode)(estado ?? 0), (int?)codigo, cancelado is { } valor ? valor != 0 : null);
    }

    private static long? LerVarint(ByteString mensagem, int numero)
    {
        using CodedInputStream leitor = mensagem.CreateCodedInput();
        uint campo = WireFormat.MakeTag(numero, WireFormat.WireType.Varint);
        uint tag;
        while ((tag = leitor.ReadTag()) != 0)
        {
            if (tag == campo)
            {
                return leitor.ReadInt64();
            }

            leitor.SkipLastField();
        }

        return null;
    }

    private static ByteString Campo(ByteString mensagem, int numero) =>
        Mensagens(mensagem, numero).SingleOrDefault() ?? ByteString.Empty;

    private static IEnumerable<ByteString> Mensagens(ByteString mensagem, int numero)
    {
        using CodedInputStream leitor = mensagem.CreateCodedInput();
        uint campo = WireFormat.MakeTag(numero, WireFormat.WireType.LengthDelimited);
        uint tag;
        while ((tag = leitor.ReadTag()) != 0)
        {
            if (tag == campo)
            {
                yield return leitor.ReadBytes();
            }
            else
            {
                leitor.SkipLastField();
            }
        }
    }
    internal sealed record ResultadoOtlp(ActivityStatusCode Estado, int? CodigoHttp, bool? Cancelado);
}
