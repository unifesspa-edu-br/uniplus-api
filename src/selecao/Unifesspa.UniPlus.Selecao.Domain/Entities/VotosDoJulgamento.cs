namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os votos de uma proposta. Nada se altera: mudar o voto acrescenta outro registro no mesmo lugar, e só o último registro de
/// cada lugar vale. Quem passa a votar por outro lugar deixa, no anterior, um registro sem sentido, e o lugar volta a ficar livre.
/// </summary>
internal sealed class VotosDoJulgamento(Guid propostaId, List<VotoDoJulgamento> registros)
{
    /// <summary>Os votos que contam: no máximo um por lugar e um por pessoa.</summary>
    internal IReadOnlyList<VotoDoJulgamento> QueContam =>
        [.. registros.GroupBy(voto => voto.LugarId).Select(doLugar => doLugar.MaxBy(voto => voto.NumeroNoLugar)!).Where(voto => !voto.DeixouOLugar)];

    /// <summary>
    /// O lugar por onde a pessoa vota, considerados os votos já dados; nulo quando ela não vota. O vice que deu o voto de
    /// qualidade não vota de novo depois que deixa de substituir a presidência.
    /// </summary>
    internal LugarDeVoto? LugarDe(AtuacaoNoJulgamento atuacao) =>
        VotoDeQualidade(atuacao.Lugares) is { FuncaoDoVoto: FuncaoNaBanca.VicePresidencia } voto && voto.FoiRegistradoPor(atuacao.Pessoa)
            && voto.LugarId != atuacao.Lugares.LugarDeQuemExerceAPresidencia
                ? null
                : ComOsVotosDados(atuacao).Lugar;

    /// <summary>O voto que conta registrado pela pessoa, por qualquer lugar; nulo quando ela não votou.</summary>
    internal VotoDoJulgamento? Da(PessoaDaBanca pessoa) => QueContam.SingleOrDefault(voto => voto.FoiRegistradoPor(pessoa));

    /// <summary>
    /// Os votos que contam em cada função e, enquanto a votação está aberta, os lugares que têm quem vote por eles e ainda não
    /// votaram. Não diz de quem é o voto nem o sentido dele.
    /// </summary>
    internal IReadOnlyList<VotosDaFuncao> PorFuncao(AtuacaoNoJulgamento atuacao, bool aberta)
    {
        IReadOnlyList<VotoDoJulgamento> queContam = QueContam;
        List<FuncaoNaBanca> semVoto = !aberta
            ? []
            : [.. ComOsVotosDados(atuacao).Lugares.ComQuemVote.ExceptBy(queContam.Select(static voto => voto.LugarId), static lugar => lugar.LugarId)
                .Select(static lugar => lugar.FuncaoDoVoto)];
        return
        [
            .. queContam.Select(static voto => voto.FuncaoDoVoto).Union(semVoto).Order().Select(funcao =>
                new VotosDaFuncao(funcao, queContam.Count(voto => voto.FuncaoDoVoto == funcao), semVoto.Count(outra => outra == funcao))),
        ];
    }

    internal IEnumerable<FieldError> RecusasDoLugar(LugarDeVoto lugar, PessoaDaBanca pessoa, SentidoDoMotivo? sentido)
    {
        if (QueContam.SingleOrDefault(voto => voto.LugarId == lugar.LugarId) is not { } atual) { yield break; }
        if (!atual.FoiRegistradoPor(pessoa)) { yield return new(null, JulgamentoDeRecursoErrors.LugarJaVotou()); }
        else if (atual.Sentido == sentido) { yield return new(null, JulgamentoDeRecursoErrors.VotoRepetido()); }
    }

    internal VotoDoJulgamento Registrar(LugarDeVoto lugar, PessoaDaBanca pessoa, SentidoDoMotivo sentido, DateTimeOffset instante)
    {
        if (QueContam.SingleOrDefault(voto => voto.FoiRegistradoPor(pessoa) && voto.LugarId != lugar.LugarId) is { } anterior)
        {
            Acrescentar(new(anterior.LugarId, anterior.DesignacaoDeQuemVotouId, anterior.FuncaoDoVoto), pessoa, null, instante);
        }

        return Acrescentar(lugar, pessoa, sentido, instante);
    }

    internal ResultadoDaContagem Contar(AtuacaoNoJulgamento atuacao)
    {
        IReadOnlyList<VotoDoJulgamento> queContam = QueContam;
        AtuacaoNoJulgamento comOsVotos = ComOsVotosDados(atuacao);
        VotoDoJulgamento? deQualidade = VotoDeQualidade(atuacao.Lugares);
        return ContagemDosVotos.Apurar(
            comOsVotos.Regra,
            [.. queContam.Select(voto => new VotoDoTitular(voto.LugarId, voto.FuncaoDoVoto, voto.Sentido!.Value, voto == deQualidade))],
            comOsVotos.Lugares.LugarDeQuemExerceAPresidencia,
            comOsVotos.VotosEsperados(queContam.Select(voto => voto.LugarId)));
    }

    /// <summary>
    /// O voto que conta de quem primeiro votou exercendo a presidência: pelo lugar dela ou, na substituição, pelo do vice. Mudar o
    /// voto não muda quem votou primeiro.
    /// </summary>
    private VotoDoJulgamento? VotoDeQualidade(LugaresDaBanca lugares)
    {
        IReadOnlyList<VotoDoJulgamento> queContam = QueContam;
        VotoDoJulgamento? primeiro = registros
            .Where(voto => FoiDadoPelaPresidencia(voto, lugares) && queContam.Any(voto.EhDoMesmoLugarEPessoa))
            .MinBy(voto => voto.RegistradoEm);
        return primeiro is null ? null : queContam.Single(primeiro.EhDoMesmoLugarEPessoa);
    }

    private static bool FoiDadoPelaPresidencia(VotoDoJulgamento voto, LugaresDaBanca lugares) =>
        voto.FuncaoDoVoto == FuncaoNaBanca.Presidencia || lugares.OViceSubstituiaAPresidencia(voto.DesignacaoDeQuemVotouId, voto.RegistradoEm);

    private AtuacaoNoJulgamento ComOsVotosDados(AtuacaoNoJulgamento atuacao) => atuacao with
    {
        Lugares = atuacao.Lugares.ComOsVotosDados(QueContam.ToDictionary(
            static voto => voto.LugarId, static voto => new PessoaDaBanca(voto.RegistradoPorEmissor, voto.RegistradoPorContaId))),
    };

    private VotoDoJulgamento Acrescentar(LugarDeVoto lugar, PessoaDaBanca pessoa, SentidoDoMotivo? sentido, DateTimeOffset instante)
    {
        int numeroNoLugar = registros.Count(voto => voto.LugarId == lugar.LugarId) + 1;
        VotoDoJulgamento voto = VotoDoJulgamento.Criar(propostaId, lugar, numeroNoLugar, sentido, pessoa, instante);
        registros.Add(voto);
        return voto;
    }
}
