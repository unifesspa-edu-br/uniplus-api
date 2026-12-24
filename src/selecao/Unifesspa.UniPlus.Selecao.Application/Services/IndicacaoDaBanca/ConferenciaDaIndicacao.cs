namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>A indicação pedida para uma análise que existe na versão que a chamada segue.</summary>
internal sealed record IndicacaoAConferir(
    ChamadaNaIndicacao Chamada, int NumeroDaVersao, AnaliseNoLugar Analise, PedidoDeIndicacao Pedido);

/// <summary>As convocações encontradas, na ordem do pedido, e as recusas, por motivo e depois por posição.</summary>
internal sealed record IndicacaoConferida(IReadOnlyList<ConvocacaoView> Convocados, IReadOnlyList<FieldError> Recusas);

/// <summary>
/// Confere a banca e cada pessoa, lidas depois dos bloqueios. Da banca que não é da análise ou que foi encerrada
/// não se confere a composição; da pessoa de outra chamada não se confere mais nada.
/// </summary>
public sealed class ConferenciaDaIndicacao(LeituraDosConvocadosNaIndicacao convocados, BancasProntasParaReceberConvocados prontas)
{
    private sealed record PessoaConferida(IdentificadorDoPedido Pedido, ConvocacaoView? Convocacao)
    {
        internal bool TemBanca { get; init; }
        internal bool SemEnvio { get; init; }
        internal bool ForaDaAnalise { get; init; }
        internal bool SemDadoNecessario { get; init; }
    }

    internal async Task<IndicacaoConferida> ConferirAsync(
        IndicacaoAConferir indicacao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IEnumerable<FieldError> daBanca = await RecusasDaBancaAsync(indicacao, instante, cancellationToken).ConfigureAwait(false);
        List<PessoaConferida> pessoas = await ConferirPessoasAsync(indicacao, cancellationToken).ConfigureAwait(false);
        return new([.. pessoas.Select(static pessoa => pessoa.Convocacao).OfType<ConvocacaoView>()],
            [.. daBanca, .. RecusasDasPessoas(pessoas)]);
    }

    private async Task<IEnumerable<FieldError>> RecusasDaBancaAsync(
        IndicacaoAConferir indicacao, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        BancaDaAnalise? banca = indicacao.Analise.Analise.Bancas.FirstOrDefault(daAnalise => daAnalise.Id == indicacao.Pedido.BancaId);
        if (banca is null) return [new("bancaId", IndicacaoDaBancaErrors.BancaDeOutraAnalise())];
        LugarQueRecebeConvocados lugar = indicacao.Analise.Lugar;
        CondicaoDasBancas condicao = await prontas.LerAsync(
            indicacao.Chamada.ProcessoSeletivoId, lugar.FaseId, lugar.EtapaId, [banca], instante, cancellationToken).ConfigureAwait(false);
        if (condicao.Encerradas.Contains(banca.Id)) return [new("bancaId", IndicacaoDaBancaErrors.BancaEncerrada())];
        return condicao.Prontas.Contains(banca.Id) ? [] : [new("bancaId", IndicacaoDaBancaErrors.BancaNaoPronta())];
    }

    private async Task<List<PessoaConferida>> ConferirPessoasAsync(IndicacaoAConferir indicacao, CancellationToken cancellationToken)
    {
        Dictionary<Guid, ConvocacaoView> daChamada = await PorIdAsync(indicacao.Chamada, cancellationToken).ConfigureAwait(false);
        ConvocacaoView[] pedidas = [.. indicacao.Pedido.Convocacoes
            .Select(pessoa => daChamada.GetValueOrDefault(pessoa.Id)).OfType<ConvocacaoView>()];
        SituacaoDosConvocados situacao = await convocados.SituacaoAsync(pedidas, cancellationToken).ConfigureAwait(false);
        AnaliseNoLugar analise = indicacao.Analise;
        IReadOnlyDictionary<Guid, Ternario> passagens = await convocados.PassamAsync(
            [.. pedidas.Where(convocacao => analise.Atende(convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo))],
            analise.Lugar, indicacao.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        return [.. indicacao.Pedido.Convocacoes.Select(pessoa => daChamada.GetValueOrDefault(pessoa.Id) is { } convocacao
            ? Conferir(new(pessoa, convocacao), analise, situacao, passagens) : new(pessoa, null))];
    }

    private async Task<Dictionary<Guid, ConvocacaoView>> PorIdAsync(ChamadaNaIndicacao chamada, CancellationToken cancellationToken) =>
        (await convocados.DaChamadaAsync(chamada, cancellationToken).ConfigureAwait(false)).ToDictionary(static convocacao => convocacao.Id);

    // Quem a análise não atende pela modalidade não tem passagem apurada.
    private static PessoaConferida Conferir(PessoaConferida pessoa, AnaliseNoLugar analise,
        SituacaoDosConvocados situacao, IReadOnlyDictionary<Guid, Ternario> passagens)
    {
        ConvocacaoView convocacao = pessoa.Convocacao!;
        Ternario passa = passagens.GetValueOrDefault(convocacao.Id, Ternario.Falso);
        return pessoa with
        {
            TemBanca = situacao.TemBanca(convocacao.Id, analise),
            SemEnvio = !situacao.EnvioConcluido(convocacao.Id, analise.Lugar),
            ForaDaAnalise = passa == Ternario.Falso,
            SemDadoNecessario = passa == Ternario.Indeterminado,
        };
    }

    private static IEnumerable<FieldError> RecusasDasPessoas(IReadOnlyList<PessoaConferida> pessoas) =>
    [
        .. Das(pessoas, static pessoa => pessoa.Convocacao is null, IndicacaoDaBancaErrors.ConvocacaoDeOutraChamada()),
        .. Das(pessoas, static pessoa => pessoa.TemBanca, IndicacaoDaBancaErrors.JaTemBanca()),
        .. Das(pessoas, static pessoa => pessoa.SemEnvio, IndicacaoDaBancaErrors.EnvioNaoConcluido()),
        .. Das(pessoas, static pessoa => pessoa.ForaDaAnalise, IndicacaoDaBancaErrors.NaoPassaPelaAnalise()),
        .. Das(pessoas, static pessoa => pessoa.SemDadoNecessario, IndicacaoDaBancaErrors.DadoAusenteNaInscricao()),
    ];

    private static IEnumerable<FieldError> Das(IReadOnlyList<PessoaConferida> pessoas, Func<PessoaConferida, bool> recusada, DomainError erro) =>
        pessoas.Where(recusada).Select(pessoa => pessoa.Pedido.Recusado(erro));
}
