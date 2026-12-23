namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne o que a pré-análise precisa saber do cadastro para conferir os pedidos de reenvio.</summary>
public sealed class ContextoDosPedidosDoCadastro(FormulariosDaBancaNaConvocacao formularios)
{
    private sealed record DoCadastro(ItemDoPedido Item, string FormularioCodigo, bool SemAcesso);

    /// <summary>Nulo quando a banca não pede reenvio.</summary>
    internal async Task<ContextoDosPedidos?> MontarAsync(ConteudoDoCadastro conteudo, EncaminhamentoDaConvocacao encaminhamento,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (conteudo.PreAnalise is not { } preAnalise)
        {
            return null;
        }

        IReadOnlyList<FormularioDaChamada> daBanca = await formularios.ListarAsync(encaminhamento.ProcessoSeletivoId, preAnalise.Banca,
            encaminhamento.InscricaoId, encaminhamento.ConvocacaoId, cancellationToken).ConfigureAwait(false);
        return Montar(conteudo, preAnalise, daBanca, instante);
    }

    internal static ContextoDosPedidos Montar(ConteudoDoCadastro conteudo, PreAnaliseDoCadastro preAnalise,
        IReadOnlyList<FormularioDaChamada> daBanca, DateTimeOffset instante) => Montar(conteudo, preAnalise, Abertos(daBanca, instante));

    // O que veio de formulário que a convocação não pede não se corrige por ela: conta como prazo encerrado.
    private static HashSet<string> Abertos(IReadOnlyList<FormularioDaChamada> daBanca, DateTimeOffset instante) =>
        [.. daBanca.Where(formulario => formulario.Prazo.PosicaoDe(instante) != PosicaoNaJanela.Depois)
            .Select(static formulario => formulario.Formulario.Codigo.Valor)];

    private static ContextoDosPedidos Montar(ConteudoDoCadastro conteudo, PreAnaliseDoCadastro preAnalise, HashSet<string> abertos)
    {
        DoCadastro[] todos = [.. Documentos(conteudo), .. conteudo.DadosDeclarados.SelectMany(Dados)];
        return new(
            [.. todos.Where(static item => !item.SemAcesso).DistinctBy(static item => item.Item).Select(item => new ItemQueAceitaPedido(
                item.Item, item.FormularioCodigo, !abertos.Contains(item.FormularioCodigo), AguardandoCorrecao: false))],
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
