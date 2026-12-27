namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os votos de uma votação de banca. Nada se altera: mudar o voto acrescenta outro registro no mesmo lugar, e só o último
/// registro de cada lugar vale. Quem passa a votar por outro lugar deixa, no anterior, um registro sem sentido, e o lugar volta
/// a ficar livre.
/// </summary>
internal static class VotosDaVotacao
{
    /// <summary>Os votos que contam: no máximo um por lugar e um por pessoa.</summary>
    internal static IReadOnlyList<TVoto> QueContam<TVoto>(IReadOnlyList<TVoto> registros)
        where TVoto : class, IRegistroDeVoto =>
        [.. registros.GroupBy(voto => voto.LugarId).Select(doLugar => doLugar.MaxBy(voto => voto.NumeroNoLugar)!).Where(voto => !voto.DeixouOLugar)];

    /// <summary>
    /// O lugar por onde a pessoa vota, considerados os votos já dados; nulo quando ela não vota. O vice que deu o voto de
    /// qualidade não vota de novo depois que deixa de substituir a presidência.
    /// </summary>
    internal static LugarDeVoto? LugarDe(IReadOnlyList<IRegistroDeVoto> registros, AtuacaoNaVotacao atuacao) =>
        VotoDeQualidade(registros, atuacao.Lugares) is { FuncaoDoVoto: FuncaoNaBanca.VicePresidencia } voto
            && FoiRegistradoPor(voto, atuacao.Pessoa) && voto.LugarId != atuacao.Lugares.LugarDeQuemExerceAPresidencia
                ? null
                : ComOsVotosDados(registros, atuacao).Lugar;

    /// <summary>O voto que conta registrado pela pessoa, por qualquer lugar; nulo quando ela não votou.</summary>
    internal static TVoto? Da<TVoto>(IReadOnlyList<TVoto> registros, PessoaDaBanca pessoa)
        where TVoto : class, IRegistroDeVoto =>
        QueContam(registros).SingleOrDefault(voto => FoiRegistradoPor(voto, pessoa));

    internal static ConflitoNoLugar ConflitoEm(
        IReadOnlyList<IRegistroDeVoto> registros, LugarDeVoto lugar, PessoaDaBanca pessoa, SentidoDoMotivo? sentido)
    {
        if (QueContam(registros).SingleOrDefault(voto => voto.LugarId == lugar.LugarId) is not { } atual) { return ConflitoNoLugar.Nenhum; }
        if (!FoiRegistradoPor(atual, pessoa)) { return ConflitoNoLugar.OutraPessoaJaVotou; }
        return atual.Sentido == sentido ? ConflitoNoLugar.MesmoSentidoDoAnterior : ConflitoNoLugar.Nenhum;
    }

    /// <summary>Quantos votos faltam para o necessário; zero quando já foi atingido.</summary>
    internal static int Faltam(int necessarios, int registrados) => Math.Max(0, necessarios - registrados);

    /// <summary>A recusa de quem não tem lugar por onde votar.</summary>
    internal static FieldError RecusaSemLugar() => new(null, VotacaoDaBancaErrors.SemLugar());

    /// <summary>A recusa que o conflito no lugar dá; vazio quando não há conflito.</summary>
    internal static IEnumerable<FieldError> RecusasDoConflito(ConflitoNoLugar conflito) => conflito switch
    {
        ConflitoNoLugar.OutraPessoaJaVotou => [new(null, VotacaoDaBancaErrors.LugarJaVotou())],
        ConflitoNoLugar.MesmoSentidoDoAnterior => [new(null, VotacaoDaBancaErrors.VotoRepetido())],
        _ => [],
    };

    /// <summary>
    /// Os registros que o voto da pessoa acrescenta, na ordem em que se guardam: o que deixa livre o lugar por onde ela votava,
    /// se mudou de lugar, e o do voto, que é sempre o último.
    /// </summary>
    /// <exception cref="InvalidOperationException">A pessoa não tem lugar na votação.</exception>
    internal static IReadOnlyList<RegistroDeVotoNovo> RegistrosDoVoto(
        IReadOnlyList<IRegistroDeVoto> registros, AtuacaoNaVotacao atuacao, SentidoDoMotivo sentido)
    {
        LugarDeVoto lugar = LugarDe(registros, atuacao) ?? throw new InvalidOperationException("A pessoa não tem lugar nesta votação.");
        RegistroDeVotoNovo voto = Novo(registros, lugar, sentido, atuacao);
        return QueContam(registros).SingleOrDefault(dado => FoiRegistradoPor(dado, atuacao.Pessoa) && dado.LugarId != lugar.LugarId) is { } anterior
            ? [Novo(registros, new(anterior.LugarId, anterior.DesignacaoDeQuemVotouId, anterior.FuncaoDoVoto), null, atuacao), voto]
            : [voto];
    }

    internal static ResultadoDaContagem Contar(IReadOnlyList<IRegistroDeVoto> registros, AtuacaoNaVotacao atuacao)
    {
        IReadOnlyList<IRegistroDeVoto> queContam = QueContam(registros);
        AtuacaoNaVotacao comOsVotos = ComOsVotosDados(registros, atuacao);
        IRegistroDeVoto? deQualidade = VotoDeQualidade(registros, atuacao.Lugares);
        return ContagemDosVotos.Apurar(
            comOsVotos.Regra,
            [.. queContam.Select(voto => new VotoDoTitular(voto.LugarId, voto.FuncaoDoVoto, voto.Sentido!.Value, voto == deQualidade))],
            comOsVotos.Lugares.LugarDeQuemExerceAPresidencia);
    }

    /// <summary>
    /// O voto que conta de quem primeiro votou exercendo a presidência: pelo lugar dela ou, na substituição, pelo do vice. Mudar o
    /// voto não muda quem votou primeiro.
    /// </summary>
    private static IRegistroDeVoto? VotoDeQualidade(IReadOnlyList<IRegistroDeVoto> registros, LugaresDaBanca lugares)
    {
        IReadOnlyList<IRegistroDeVoto> queContam = QueContam(registros);
        IRegistroDeVoto? primeiro = registros
            .Where(voto => FoiDadoPelaPresidencia(voto, lugares) && queContam.Any(outro => SaoDoMesmoLugarEPessoa(voto, outro)))
            .MinBy(voto => voto.RegistradoEm);
        return primeiro is null ? null : queContam.Single(outro => SaoDoMesmoLugarEPessoa(primeiro, outro));
    }

    private static bool FoiDadoPelaPresidencia(IRegistroDeVoto voto, LugaresDaBanca lugares) =>
        voto.FuncaoDoVoto == FuncaoNaBanca.Presidencia || lugares.OViceSubstituiaAPresidencia(voto.DesignacaoDeQuemVotouId, voto.RegistradoEm);

    private static AtuacaoNaVotacao ComOsVotosDados(IReadOnlyList<IRegistroDeVoto> registros, AtuacaoNaVotacao atuacao) => atuacao with
    {
        Lugares = atuacao.Lugares.ComOsVotosDados(QueContam(registros).ToDictionary(
            static voto => voto.LugarId, static voto => QuemRegistrou(voto))),
    };

    private static RegistroDeVotoNovo Novo(
        IReadOnlyList<IRegistroDeVoto> registros, LugarDeVoto lugar, SentidoDoMotivo? sentido, AtuacaoNaVotacao atuacao) =>
        new(lugar, registros.Count(voto => voto.LugarId == lugar.LugarId) + 1, sentido, atuacao.Pessoa, atuacao.Instante);

    private static PessoaDaBanca QuemRegistrou(IRegistroDeVoto voto) => new(voto.RegistradoPorEmissor, voto.RegistradoPorContaId);

    private static bool FoiRegistradoPor(IRegistroDeVoto voto, PessoaDaBanca pessoa) => QuemRegistrou(voto).EhAMesmaPessoaQue(pessoa);

    private static bool SaoDoMesmoLugarEPessoa(IRegistroDeVoto um, IRegistroDeVoto outro) =>
        um.LugarId == outro.LugarId && FoiRegistradoPor(um, QuemRegistrou(outro));
}
