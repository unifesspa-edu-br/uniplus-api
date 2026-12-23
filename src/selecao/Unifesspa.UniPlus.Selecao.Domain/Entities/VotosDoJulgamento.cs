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

    /// <summary>O lugar por onde a pessoa vota, considerados os votos já dados; nulo quando ela não vota.</summary>
    internal LugarDeVoto? LugarDe(AtuacaoNoJulgamento atuacao) => ComOsVotosDados(atuacao).Lugar;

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
        return ContagemDosVotos.Apurar(
            comOsVotos.Regra,
            [.. queContam.Select(voto => new VotoDoTitular(voto.LugarId, voto.FuncaoDoVoto, voto.Sentido!.Value))],
            comOsVotos.Lugares.LugarDeQuemExerceAPresidencia,
            comOsVotos.VotosEsperados(queContam.Select(voto => voto.LugarId)));
    }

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
