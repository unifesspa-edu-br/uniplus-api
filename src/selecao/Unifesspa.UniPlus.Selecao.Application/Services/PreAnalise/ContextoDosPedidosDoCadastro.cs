namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne o que a pré-análise precisa saber do cadastro para conferir os pedidos de reenvio.</summary>
public sealed class ContextoDosPedidosDoCadastro(FormulariosDaBancaNaConvocacao formularios, PedidosEntreguesDaConvocacao entregues)
{
    private sealed record DoCadastro(ItemDoPedido Item, string FormularioCodigo, bool SemAcesso);

    /// <summary>Nulo quando a banca não pede reenvio.</summary>
    internal async Task<ContextoDosPedidos?> MontarAsync(ConteudoDoCadastro conteudo,
        (Guid AvaliacaoId, EncaminhamentoDaConvocacao Encaminhamento) cadastro, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        if (conteudo.PreAnalise is not { } preAnalise)
        {
            return null;
        }

        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        ConvocacaoDaPessoa? convocacao = await formularios.LerAsync(encaminhamento.ProcessoSeletivoId, encaminhamento.InscricaoId,
            encaminhamento.ConvocacaoId, cancellationToken).ConfigureAwait(false);
        return convocacao is null
            ? Montar(conteudo, preAnalise, [], instante, new HashSet<ItemDoPedido>())
            : await DaConvocacaoAsync((conteudo, preAnalise), cadastro, convocacao, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ContextoDosPedidos> DaConvocacaoAsync((ConteudoDoCadastro Conteudo, PreAnaliseDoCadastro PreAnalise) lido,
        (Guid AvaliacaoId, EncaminhamentoDaConvocacao Encaminhamento) cadastro, ConvocacaoDaPessoa convocacao, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        EntregaDaPreAnalise entrega = await entregues
            .LerAsync(cadastro.Encaminhamento.InscricaoId, convocacao, instante, cancellationToken).ConfigureAwait(false);
        return Montar(lido.Conteudo, lido.PreAnalise, FormulariosDaBancaNaConvocacao.DaProdutora(convocacao, lido.PreAnalise.Banca),
            instante, entrega.AguardandoCorrecao(cadastro.AvaliacaoId));
    }

    internal static ContextoDosPedidos Montar(ConteudoDoCadastro conteudo, PreAnaliseDoCadastro preAnalise,
        IReadOnlyList<FormularioDaChamada> daBanca, DateTimeOffset instante, IReadOnlySet<ItemDoPedido> aguardando) =>
        Montar(conteudo, preAnalise, Abertos(daBanca, instante), aguardando);

    // O que veio de formulário que a convocação não pede não se corrige por ela: conta como prazo encerrado.
    internal static HashSet<string> Abertos(IReadOnlyList<FormularioDaChamada> daBanca, DateTimeOffset instante) =>
        [.. daBanca.Where(formulario => formulario.Prazo.PosicaoDe(instante) != PosicaoNaJanela.Depois)
            .Select(static formulario => formulario.Formulario.Codigo.Valor)];

    private static ContextoDosPedidos Montar(ConteudoDoCadastro conteudo, PreAnaliseDoCadastro preAnalise, HashSet<string> abertos,
        IReadOnlySet<ItemDoPedido> aguardando)
    {
        DoCadastro[] todos = [.. Documentos(conteudo), .. conteudo.DadosDeclarados.SelectMany(Dados)];
        return new(
            [.. todos.Where(static item => !item.SemAcesso).DistinctBy(static item => item.Item).Select(item => new ItemQueAceitaPedido(
                item.Item, item.FormularioCodigo, !abertos.Contains(item.FormularioCodigo), aguardando.Contains(item.Item)))],
            [.. todos.Where(static item => item.SemAcesso).Select(static item => item.Item)],
            [.. preAnalise.Motivos.Select(static motivo => motivo.MotivoDeDecisaoId)]);
    }

    private static IEnumerable<DoCadastro> Documentos(ConteudoDoCadastro conteudo) =>
        conteudo.Documentos.Lido.Documentos.Where(static documento => !documento.Dispensada).Select(static documento => new DoCadastro(
            new(documento.Exigencia.Id, DadoCodigo: null, documento.OcorrenciaId), documento.Exigencia.FormularioCodigo.Valor,
            documento.SemAcesso));

    private static IEnumerable<DoCadastro> Dados(SecaoDeclaradaDto secao) =>
    [
        .. secao.Itens.Select(dado => Dado(secao, dado, ocorrenciaId: null)),
        .. secao.Grupos.SelectMany(static grupo => grupo.Ocorrencias)
            .SelectMany(ocorrencia => ocorrencia.Itens.Select(dado => Dado(secao, dado, ocorrencia.Id))),
    ];

    private static DoCadastro Dado(SecaoDeclaradaDto secao, DadoAnalisadoDto dado, string? ocorrenciaId) =>
        new(new(ExigenciaId: null, dado.DadoCodigo, ocorrenciaId), secao.FormularioCodigo, dado.SemAcesso);
}
