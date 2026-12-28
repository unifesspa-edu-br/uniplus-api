namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record OpcoesDoRecursoSemBanca(
    QuemEscolheABancaDoRecurso? QuemEscolheABanca, bool PodeEncaminhar, bool PodeIndicar, IReadOnlySet<Guid> BancasQuePodemReceber)
{
    internal static OpcoesDoRecursoSemBanca DaChamada(RecursoDeChamadaParaAUnidade recurso, IReadOnlySet<Guid> encerradas)
    {
        SituacaoDoEncaminhamentoDaChamada situacao = recurso.Decisao.Situacao;
        if (situacao is SituacaoDoEncaminhamentoDaChamada.ConvocacaoNaoEncontrada or SituacaoDoEncaminhamentoDaChamada.AnaliseNaoIdentificada
            or SituacaoDoEncaminhamentoDaChamada.BancasMudaram || SemBancaDefinida(recurso)) { return new(null, false, false, new HashSet<Guid>()); }
        if (situacao == SituacaoDoEncaminhamentoDaChamada.Escolhida)
        {
            return new(QuemEscolheABancaDoRecurso.Sistema, ConferenciaDoEncaminhamentoPelaUnidade.Encaminhar(recurso).IsSuccess,
                false, new HashSet<Guid> { recurso.Decisao.Banca!.Value });
        }
        bool manual = situacao == SituacaoDoEncaminhamentoDaChamada.UnidadeEscolheABanca;
        HashSet<Guid> possiveis = BancasIndicaveis(recurso, encerradas);
        // Sem destino no edital, o sistema sempre recusaria escolher: só resta a unidade indicar.
        bool semDestino = situacao == SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido;
        return new(manual ? QuemEscolheABancaDoRecurso.Unidade : QuemEscolheABancaDoRecurso.Sistema,
            !manual && !semDestino, manual || semDestino || possiveis.Count > 0, possiveis);
    }

    internal static OpcoesDoRecursoSemBanca ForaDeChamada(IReadOnlyList<Guid> possiveis, IReadOnlySet<Guid> encerradas)
    {
        bool encaminhar = ConferenciaDoEncaminhamentoPelaUnidade.EncaminharForaDeChamada(possiveis, encerradas, Guid.Empty).IsSuccess;
        HashSet<Guid> bancas = encaminhar ? [possiveis[0]] : [];
        return new(QuemEscolheABancaDoRecurso.Sistema, encaminhar, false, bancas);
    }

    // Ninguém avaliou a pessoa, e a regra não aceita banca nenhuma: encaminhar e indicar seriam sempre recusados.
    private static bool SemBancaDefinida(RecursoDeChamadaParaAUnidade recurso) =>
        recurso.Bancas is { Dedicadas: false } bancas
        && recurso.Aptidao?.Parecer is { Situacao: SituacaoDoParecerDaDecisao.SemParecer } parecer
        && BancasQueAUnidadePodeIndicar.PeloEdital(
            [.. bancas.QueAtendem.Select(static banca => banca.Id)], bancas.Dedicadas, bancas.Declaracao, parecer).Count == 0;

    private static HashSet<Guid> BancasIndicaveis(RecursoDeChamadaParaAUnidade recurso, IReadOnlySet<Guid> encerradas) =>
        recurso.Bancas is null ? [] : recurso.Bancas.QueAtendem.Select(static banca => banca.Id)
            .Where(id => ConferenciaDoEncaminhamentoPelaUnidade.Indicar(recurso, id, encerradas).IsSuccess).ToHashSet();
}
