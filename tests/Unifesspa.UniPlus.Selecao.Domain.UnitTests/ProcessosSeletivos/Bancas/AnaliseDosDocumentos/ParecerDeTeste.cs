namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Um cadastro fictício com três documentos a decidir, dos quais o segundo pede as datas, os motivos da banca e a lista de conferência dela.</summary>
internal static class ParecerDeTeste
{
    internal const string ArquivoLegivel = "arquivo_legivel";
    internal const string DocumentoAssinado = "documento_assinado";

    internal static readonly Guid AvaliacaoId = Guid.Parse("01990000-0000-7000-8000-000000000001");
    internal static readonly Guid EtapaDaBancaId = Guid.Parse("01990000-0000-7000-8000-000000000002");
    internal static readonly Guid MotivoFavoravelId = Guid.Parse("01990000-0000-7000-8000-000000000003");
    internal static readonly Guid MotivoDesfavoravelId = Guid.Parse("01990000-0000-7000-8000-000000000004");
    internal static readonly Guid IdDesconhecido = Guid.Parse("01990000-0000-7000-8000-000000000005");

    internal static readonly DateOnly Emissao = new(2026, 11, 3);
    internal static readonly DateOnly Vencimento = new(2036, 11, 3);

    internal static readonly MotivoDoParecer[] Motivos =
    [
        new(MotivoFavoravelId, SentidoDoMotivo.Favoravel),
        new(MotivoDesfavoravelId, SentidoDoMotivo.Desfavoravel),
    ];

    internal static readonly string[] Chaves = [ArquivoLegivel, DocumentoAssinado];

    internal static readonly ItensDaAnalise Analise = ComTresDocumentosObrigatorios();

    internal static ItemDaAnalise Primeiro => Analise.ADecidir[0];

    internal static ItemDaAnalise Segundo => Analise.ADecidir[1];

    internal static ItemDaAnalise Terceiro => Analise.ADecidir[2];

    /// <summary>O aceite do documento, com as datas que a exigência dele pede.</summary>
    internal static DecisaoInformada Aceito(ItemDaAnalise item) => new(item.ItemId, "ACEITO", null, null, null,
        item.PedeDataDeEmissao ? Emissao : null, item.PedeDataDeVencimento ? Vencimento : null);

    internal static DecisaoInformada NaoAceito(ItemDaAnalise item) =>
        new(item.ItemId, "NAO_ACEITO", MotivoDesfavoravelId, "A declaração não está assinada.", null, null, null);

    /// <summary>Um parecer válido em que todos os documentos são aceitos.</summary>
    internal static ParecerInformado TudoAceito() => new(
        MotivoFavoravelId, "Os documentos atendem ao edital.", [Aceito(Primeiro), Aceito(Segundo), Aceito(Terceiro)], TodasAtendidas());

    /// <summary>Um parecer válido em que só o primeiro documento não é aceito, com a decisão informada.</summary>
    internal static ParecerInformado ComPrimeiroNaoAceito(DecisaoInformada decisao) => new(
        null, null, [decisao, Aceito(Segundo), Aceito(Terceiro)], TodasAtendidas());

    internal static Result<ParecerConferido> Conferir(ParecerInformado parecer, params Guid[] itensSemAcesso) =>
        ParecerConferido.Conferir(parecer, Analise, itensSemAcesso, Motivos, Chaves);

    internal static Result<ParecerConferido> Conferir(ItensDaAnalise analise, ParecerInformado parecer) =>
        ParecerConferido.Conferir(parecer, analise, [], Motivos, Chaves);

    /// <summary>O campo e o código de cada recusa, na ordem em que saem.</summary>
    internal static (string? Campo, string Codigo)[] Recusas(Result<ParecerConferido> resultado) =>
        [.. resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code))];

    private static ItensDaAnalise ComTresDocumentosObrigatorios()
    {
        DocumentoExigido[] documentos = [AnaliseDeTeste.Documento(), AnaliseDeTeste.DocumentoComDatas(), AnaliseDeTeste.Documento()];
        return AnaliseDeTeste.Analise(
            [.. documentos.Select(static documento => AnaliseDeTeste.RegraDe(documento))],
            [.. documentos.Select(static documento => AnaliseDeTeste.Enviada(documento))]);
    }

    private static MarcacaoInformada[] TodasAtendidas() => [new(ArquivoLegivel, "ATENDIDO"), new(DocumentoAssinado, "ATENDIDO")];
}
