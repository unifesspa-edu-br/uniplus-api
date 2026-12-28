namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma edição do ENEM que a pessoa indicou: o que o INEP respondeu e a nota vigente em cada curso escolhido.</summary>
/// <param name="NotaPorOferta">Nula no curso em que não há nota vigente.</param>
/// <param name="SemLinhaConcorrente">Os cursos em que o edital elimina todas as linhas divergentes do arquivo do INEP.</param>
/// <param name="AguardandoDecisao">Os cursos em que a banca ainda precisa decidir o conflito.</param>
/// <remarks>
/// A resposta do INEP e a nota podem vir de arquivos diferentes, quando um arquivo antigo responde a um envio novo: por isso o conflito
/// se apura pelas duas (ADR-0149, Emendas 2 e 3).
/// </remarks>
internal sealed record NotasDaInscricaoNaEdicao(
    Guid InscricaoId, EdicaoDoEnemDaNota Edicao, EvidenciaDoRetornoDoInep Retorno, IReadOnlyDictionary<Guid, AvaliacaoVigente?> NotaPorOferta,
    IReadOnlyCollection<Guid> SemLinhaConcorrente, IReadOnlyCollection<Guid> AguardandoDecisao)
{
    internal bool SemResultado => Retorno.Forma == FormaDaEvidenciaDoInep.SemResultado;

    private bool InepTrouxeResultado => Retorno.Forma is FormaDaEvidenciaDoInep.ComResultado or FormaDaEvidenciaDoInep.ConflitoPendente;

    private bool TemResultado => InepTrouxeResultado || NotaPorOferta.Keys.Any(Corrigida);

    private bool Corrigida(Guid oferta) => NotaPorOferta[oferta] is { VeioDeRecurso: true };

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
        || (TemResultado && (CursosAguardandoDecisao.Any() || CursosComAvaliacaoEmConflito.Any()));

    private IEnumerable<Guid> CursosAguardandoDecisao =>
        InepTrouxeResultado ? NotaPorOferta.Keys.Where(AguardandoDecisao.Contains) : [];

    private IEnumerable<Guid> CursosComAvaliacaoEmConflito =>
        NotaPorOferta.Where(static par => par.Value?.Situacao == SituacaoDaAvaliacao.EmConflito).Select(static par => par.Key);

    // O curso em que nenhuma linha concorre também não tem avaliação, mas a pendência dele é outra.
    private IEnumerable<Guid> CursosSemAvaliacao =>
        NotaPorOferta.Where(par => par.Value is null && !SemLinhaConcorrente.Contains(par.Key)).Select(static par => par.Key);

    /// <summary>Os cursos em que o conflito ainda impede a nota; nenhum quando não há conflito sem decisão.</summary>
    /// <exception cref="InvalidOperationException">
    /// O retorno diz que há conflito pendente e todos os cursos têm nota apurada sem correção de recurso: as duas leituras não combinam.
    /// </exception>
    internal IReadOnlyList<Guid> CursosEmConflito()
    {
        if (!ConflitoSemDecisao) return [];
        Guid[] marcados = [.. NotaPorOferta.Keys.Where(curso => CursosAguardandoDecisao.Contains(curso) || CursosComAvaliacaoEmConflito.Contains(curso))];
        // O conflito gravado sem as linhas não marca curso algum: ele fica nos cursos que estão sem nota.
        Guid[] cursos = marcados.Length > 0 ? marcados : [.. CursosSemAvaliacao];
        if (cursos.Length == 0 && NotaPorOferta.Values.All(static nota => nota is not null) && NotaPorOferta.Keys.Any(Corrigida))
            return [.. NotaPorOferta.Keys];
        return cursos.Length > 0 || NotaPorOferta.Any(par => par.Value is null && SemLinhaConcorrente.Contains(par.Key)) ? cursos : throw new InvalidOperationException(
            $"O retorno do INEP para a inscrição {InscricaoId} na edição {Edicao.Codigo} tem conflito pendente, mas todos os cursos têm nota apurada.");
    }

    // Com conflito sem decisão não se sabe ainda se o curso terá nota: a pendência é só o conflito.
    internal IEnumerable<Guid> CursosSemNota() => TemResultado && !ConflitoSemDecisao ? CursosSemAvaliacao : [];

    internal IEnumerable<Guid> CursosSemLinhaConcorrente() => InepTrouxeResultado ? NotaPorOferta.Keys.Where(SemLinhaConcorrente.Contains) : [];

    internal IEnumerable<Guid> CursosComNotaDivergente(EditalParaApuracaoDaNota edital) =>
        TemResultado ? NotaPorOferta.Where(par => par.Value is { Situacao: SituacaoDaAvaliacao.Apurada } nota && Diverge(nota, edital)).Select(static par => par.Key) : [];

    // A nota decidida em recurso vale sem linha do INEP, apenas no curso corrigido.
    internal EdicaoDoEnemNaOferta Na(Guid oferta) => new(Edicao, Corrigida(oferta) ? EvidenciaDoRetornoDoInep.ComResultado(Edicao.Ano) : Retorno,
        NotaPorOferta[oferta]?.Media, NotaPorOferta[oferta]?.Areas ?? []);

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
