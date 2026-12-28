namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

internal enum QuemEscolheABancaDoRecurso { Sistema, Unidade }

internal sealed record OpcoesDoRecursoSemBanca(
    QuemEscolheABancaDoRecurso? QuemEscolheABanca, bool PodeEncaminhar, bool PodeIndicar, IReadOnlySet<Guid> BancasQuePodemReceber)
{
    internal static OpcoesDoRecursoSemBanca DaChamada(RecursoDeChamadaParaAUnidade recurso, IReadOnlySet<Guid> encerradas)
    {
        SituacaoDoEncaminhamentoDaChamada situacao = recurso.Decisao.Situacao;
        if (situacao is SituacaoDoEncaminhamentoDaChamada.ConvocacaoNaoEncontrada or SituacaoDoEncaminhamentoDaChamada.AnaliseNaoIdentificada
            or SituacaoDoEncaminhamentoDaChamada.BancasMudaram) { return new(null, false, false, new HashSet<Guid>()); }
        if (situacao == SituacaoDoEncaminhamentoDaChamada.Escolhida)
        {
            return new(QuemEscolheABancaDoRecurso.Sistema, ConferenciaDoEncaminhamentoPelaUnidade.Encaminhar(recurso).IsSuccess,
                false, new HashSet<Guid> { recurso.Decisao.Banca!.Value });
        }
        HashSet<Guid> possiveis = BancasIndicaveis(recurso, encerradas);
        bool manual = situacao == SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca;
        // Sem destino no edital, o sistema sempre recusaria escolher: só resta a unidade indicar.
        bool semDestino = situacao == SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido;
        bool indicar = manual || semDestino || possiveis.Count > 0;
        return new(manual ? QuemEscolheABancaDoRecurso.Unidade : QuemEscolheABancaDoRecurso.Sistema, !manual && !semDestino, indicar, possiveis);
    }

    internal static OpcoesDoRecursoSemBanca ForaDeChamada(IReadOnlyList<Guid> possiveis, IReadOnlySet<Guid> encerradas)
    {
        bool encaminhar = ConferenciaDoEncaminhamentoPelaUnidade.EncaminharForaDeChamada(possiveis, encerradas, Guid.Empty).IsSuccess;
        HashSet<Guid> bancas = encaminhar ? [possiveis[0]] : [];
        return new(QuemEscolheABancaDoRecurso.Sistema, encaminhar, false, bancas);
    }

    private static HashSet<Guid> BancasIndicaveis(RecursoDeChamadaParaAUnidade recurso, IReadOnlySet<Guid> encerradas) =>
        recurso.Bancas is null ? [] : recurso.Bancas.QueAtendem.Select(static banca => banca.Id)
            .Where(id => ConferenciaDoEncaminhamentoPelaUnidade.Indicar(recurso, id, encerradas).IsSuccess).ToHashSet();
}
