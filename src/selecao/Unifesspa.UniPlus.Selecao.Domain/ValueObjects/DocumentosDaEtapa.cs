namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>O que uma etapa analisa de uma pessoa candidata: os documentos que ela tem de apresentar e os dados que os exigem.</summary>
/// <param name="Documentos">
/// Os documentos das exigências informadas, da pessoa candidata e de cada membro, na ordem das regras: os que se aplicam e os que ainda
/// não se sabe se se aplicam (<see cref="Indefinida"/>).
/// </param>
/// <param name="Dados">Os dados analisados, pelo código.</param>
/// <param name="PublicoIndefinido">Se não se sabe se a pessoa passa pela etapa.</param>
/// <param name="Comprovacao">Todas as regras de comprovação da versão diante do que a pessoa enviou, e não só as da etapa.</param>
internal sealed record DocumentosDaEtapa(
    IReadOnlyList<DocumentoAvaliado> Documentos, DadosAnalisados Dados, bool PublicoIndefinido, ComprovacaoDoCadastro Comprovacao)
{
    /// <summary>
    /// Os documentos da etapa que uma resposta do formulário dispensou; nulo para a banca que não os recebe e quando não se sabe se a pessoa
    /// passa pela etapa.
    /// </summary>
    internal IReadOnlyList<DocumentoDispensado>? Dispensados { get; init; }

    /// <summary>O de quem não passa pela etapa.</summary>
    internal static DocumentosDaEtapa Nenhum(ComprovacaoDoCadastro comprovacao) =>
        new([], DadosAnalisados.Nenhum, PublicoIndefinido: false, comprovacao);

    /// <summary>Se ainda não se sabe se a pessoa tem de apresentar o documento.</summary>
    internal bool Indefinida(DocumentoAvaliado documento) => PublicoIndefinido || !SeAplica(documento);

    /// <summary>Se a exigência se aplica à pessoa, tenha o documento sido entregue ou não.</summary>
    internal static bool SeAplica(DocumentoAvaliado documento) =>
        documento.Situacao is SituacaoDoDocumento.Satisfeita or SituacaoDoDocumento.Pendente;
}
