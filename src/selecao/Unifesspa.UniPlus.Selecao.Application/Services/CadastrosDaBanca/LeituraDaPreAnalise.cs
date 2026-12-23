namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PreAnaliseLida(PreAnaliseDoCadastroDto? PreAnalise, RascunhoDaConferenciaDto? Rascunho);

/// <summary>O que a leitura do cadastro leva a mais para a banca de pré-análise.</summary>
public sealed class LeituraDaPreAnalise(FormulariosDaBancaNaConvocacao formularios,
    IPreenchimentoDaConvocacaoRepository preenchimentos, TimeProvider relogio)
{
    internal async Task<PreAnaliseLida> LerAsync(ConteudoDoCadastro conteudo, EncaminhamentoDaConvocacao encaminhamento,
        MarcacoesSalvas? salvas, CancellationToken cancellationToken)
    {
        if (conteudo.PreAnalise is not { } preAnalise)
        {
            return new(null, salvas?.Rascunho);
        }

        DateTimeOffset instante = relogio.GetUtcNow();
        IReadOnlyList<FormularioDaChamada> daBanca = await formularios.ListarAsync(encaminhamento.ProcessoSeletivoId, preAnalise.Banca,
            encaminhamento.InscricaoId, encaminhamento.ConvocacaoId, cancellationToken).ConfigureAwait(false);
        HashSet<string> enviados = await EnviadosAsync(encaminhamento, cancellationToken).ConfigureAwait(false);
        return new(
            new([.. daBanca.Where(formulario => enviados.Contains(formulario.Formulario.Codigo.Valor))
                    .Select(formulario => Formulario(formulario, instante))],
                [.. preAnalise.Motivos.Select(static motivo => new MotivoDaPreAnaliseDto(motivo.MotivoDeDecisaoId, motivo.Codigo, motivo.Descricao))]),
            salvas is null ? null : ComOsPedidos(salvas, ContextoDosPedidosDoCadastro.Montar(conteudo, preAnalise, daBanca, instante)));
    }

    private async Task<HashSet<string>> EnviadosAsync(EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken) =>
        [.. (await preenchimentos.ListarSituacoesAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false))
            .Where(situacao => situacao.ConvocacaoId == encaminhamento.ConvocacaoId && situacao.Situacao == SituacaoDoPreenchimento.Enviado)
            .Select(static situacao => situacao.FormularioCodigo)];

    private static FormularioDaPreAnaliseDto Formulario(FormularioDaChamada formulario, DateTimeOffset instante) =>
        new(formulario.Formulario.Codigo.Valor, formulario.Formulario.Titulo, formulario.Prazo.Fim,
            formulario.Prazo.PosicaoDe(instante) == PosicaoNaJanela.Depois);

    // O pedido sobre item que a permissão não deixa ler, ou que saiu do cadastro, não volta na leitura.
    private static RascunhoDaConferenciaDto ComOsPedidos(MarcacoesSalvas salvas, ContextoDosPedidos contexto) => salvas.Rascunho with
    {
        Pedidos = [.. salvas.Conteudo.Pedidos.SelectMany(pedido => contexto.Itens.Where(item => item.Item == pedido.Item)
            .Select(item => new PedidoDoRascunhoDto(pedido.Item.ExigenciaId, pedido.Item.DadoCodigo, pedido.Item.OcorrenciaId,
                pedido.FormularioCodigo, pedido.MotivoId, pedido.Explicacao, item.PrazoEncerrado)))],
        ParecerPreliminar = salvas.Conteudo.ParecerPreliminar is { } parecer ? new(parecer.MotivoId, parecer.Texto) : null,
    };
}
