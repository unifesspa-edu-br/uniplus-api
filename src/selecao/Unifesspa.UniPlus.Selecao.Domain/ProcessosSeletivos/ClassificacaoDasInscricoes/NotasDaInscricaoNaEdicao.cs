namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma edição do ENEM que a pessoa indicou: o que o INEP respondeu e a nota vigente em cada curso escolhido.</summary>
/// <param name="NotaPorOferta">Nula no curso em que não há nota vigente.</param>
/// <remarks>
/// A resposta do INEP e a nota podem vir de arquivos diferentes, quando um arquivo antigo responde a um envio novo: por isso o conflito
/// se apura pelas duas (ADR-0149, Emendas 2 e 3).
/// </remarks>
internal sealed record NotasDaInscricaoNaEdicao(
    Guid InscricaoId, EdicaoDoEnemDaNota Edicao, EvidenciaDoRetornoDoInep Retorno, IReadOnlyDictionary<Guid, AvaliacaoVigente?> NotaPorOferta)
{
    private bool TemResultado => Retorno.Forma is FormaDaEvidenciaDoInep.ComResultado or FormaDaEvidenciaDoInep.ConflitoPendente;

    /// <exception cref="InvalidOperationException">
    /// As inscrições ainda estão abertas, ou o retorno diz que a pessoa não indicou a edição: quem chama não podia ter chegado aqui.
    /// </exception>
    internal bool ConsultaIncompleta => Retorno.Forma switch
    {
        FormaDaEvidenciaDoInep.ConsultaIncompleta or FormaDaEvidenciaDoInep.ConsultaAindaNaoGerada or FormaDaEvidenciaDoInep.InscricaoForaDoUltimoEnvio => true,
        FormaDaEvidenciaDoInep.ComResultado or FormaDaEvidenciaDoInep.ConflitoPendente or FormaDaEvidenciaDoInep.SemResultado => false,
        _ => throw new InvalidOperationException($"O retorno do INEP para a inscrição {InscricaoId} não permite conferir as notas: {Retorno.Forma}."),
    };

    internal bool ConflitoSemDecisao => Retorno.Forma == FormaDaEvidenciaDoInep.ConflitoPendente
        || (TemResultado && NotaPorOferta.Values.Any(static nota => nota?.Situacao == SituacaoDaAvaliacao.EmConflito));

    // Com conflito sem decisão não se sabe ainda se o curso terá nota: a pendência é só o conflito.
    internal IEnumerable<Guid> CursosSemNota() =>
        TemResultado && !ConflitoSemDecisao ? NotaPorOferta.Where(static par => par.Value is null).Select(static par => par.Key) : [];

    internal IEnumerable<Guid> CursosComNotaDivergente(EditalParaApuracaoDaNota edital) =>
        TemResultado ? NotaPorOferta.Where(par => par.Value is { Situacao: SituacaoDaAvaliacao.Apurada } nota && Diverge(nota, edital)).Select(static par => par.Key) : [];

    internal EdicaoDoEnemNaOferta Na(Guid oferta) => new(Edicao, Retorno, NotaPorOferta[oferta]?.Media, NotaPorOferta[oferta]?.Areas ?? []);

    // O grupo é o que o curso tem na versão vigente, e não o gravado com a nota. Os produtos cruzados comparam as médias sem dividir.
    private bool Diverge(AvaliacaoVigente nota, EditalParaApuracaoDaNota edital)
    {
        MediaPonderada gravada = nota.Media ?? throw new InvalidOperationException($"A nota apurada da inscrição {InscricaoId} está sem a média.");
        IReadOnlyList<PesoDaArea> pesos = ApuracaoDaNotaDoEnem.PesosDo(edital.Quadro, ApuracaoDaNotaDoEnem.GrupoDa(edital.GrupoPorOferta, nota.OfertaCursoId));
        MediaPonderada vigente = ApuracaoDaNotaDoEnem.Apurar([.. nota.Areas.Select(static area => new ResultadoDaAreaNoRetorno(area.AreaCodigo, area.Nota, area.Situacao))], pesos);
        return gravada.SomaPonderada * vigente.SomaDosPesos != vigente.SomaPonderada * gravada.SomaDosPesos;
    }

    /// <summary>Só a identidade da inscrição e a edição: a nota não pode sair em registro nem em mensagem.</summary>
    public override string ToString() => $"Inscrição {InscricaoId}, ENEM {Edicao.Codigo}";
}
