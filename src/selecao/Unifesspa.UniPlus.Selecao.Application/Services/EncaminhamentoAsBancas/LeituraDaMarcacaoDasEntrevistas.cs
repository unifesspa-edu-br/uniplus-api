namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

internal sealed record DadosDaMarcacaoDasEntrevistas(
    IReadOnlyList<ConvocacaoEmEspera> Espera, TrabalhoDasBancas Trabalho, List<BancaParaEntrevista> Bancas);

public sealed class LeituraDaMarcacaoDasEntrevistas(
    LeituraDaEsperaPorEntrevista espera, ITrabalhoDasBancasReader trabalho, BancasProntasParaReceberConvocados prontas,
    IAgendaDasBancasRepository agenda, IEncaminhamentosDaConvocacaoRepository encaminhamentos)
{
    internal async Task<DadosDaMarcacaoDasEntrevistas?> LerAsync(
        Guid processoId, Guid chamadaId, AnaliseDevida analise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoEmEspera> pessoas = await espera.ListarEsperaAsync(chamadaId, analise.PrimeiraBancaId, cancellationToken).ConfigureAwait(false);
        if (pessoas.Count == 0) return null;
        (TrabalhoDasBancas periodos, List<BancaParaEntrevista> bancas) = await LerBancasAsync(
            processoId, chamadaId, pessoas[0].Convocacao.NumeroDaChamada, analise, instante, cancellationToken).ConfigureAwait(false);
        return new(pessoas, periodos, bancas);
    }

    internal async Task<(TrabalhoDasBancas Trabalho, List<BancaParaEntrevista> Bancas)> LerBancasAsync(
        Guid processoId, Guid chamadaId, int numeroDaChamada, AnaliseDevida analise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. analise.Bancas.Select(static b => b.Id)];
        TrabalhoDasBancas periodos = await trabalho.ObterAsync(new(processoId, analise.PrimeiraBancaId,
            numeroDaChamada, ids), cancellationToken).ConfigureAwait(false);
        CondicaoDasBancas condicao = await prontas.LerAsync(processoId, analise.FaseId, analise.EtapaId, analise.Bancas, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<HorarioOcupadoDaBanca> ocupados = await agenda.ListarHorariosOcupadosAsync(processoId, ids, instante, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> contagem = await encaminhamentos.ContarPessoasPorBancaAsync(chamadaId, ids, cancellationToken).ConfigureAwait(false);
        return (periodos, MontarBancas(analise.Bancas, condicao, ocupados, contagem));
    }

    private static List<BancaParaEntrevista> MontarBancas(IReadOnlyList<BancaDaAnalise> bancas, CondicaoDasBancas condicao,
        IReadOnlyList<HorarioOcupadoDaBanca> ocupados, IReadOnlyDictionary<Guid, int> contagem) =>
        [.. bancas.Where(b => !condicao.Encerradas.Contains(b.Id) && condicao.Composicoes.ContainsKey(b.Id))
            .Select(b => new BancaParaEntrevista(b.Id, condicao.Composicoes[b.Id], b.Composicao, contagem.GetValueOrDefault(b.Id),
                [.. ocupados.Where(o => o.BancaId == b.Id).Select(static o => new PeriodoDeTrabalho(o.Inicio, o.Fim))]))];
}
