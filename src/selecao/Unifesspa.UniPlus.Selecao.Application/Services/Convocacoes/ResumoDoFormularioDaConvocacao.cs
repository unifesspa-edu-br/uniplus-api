namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Enums;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O que a inscrição já enviou, visto de uma convocação, para o resumo dos formulários dela.</summary>
/// <param name="Situacoes">A situação de cada formulário em todas as convocações da inscrição.</param>
/// <param name="Comprovantes">Quantos comprovantes cada formulário emitiu em cada convocação.</param>
/// <param name="FormulariosComArquivoAlterado">Os que têm, nesta convocação, arquivo mudado depois do envio.</param>
internal sealed record EnviosNoResumo(
    IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> Situacoes,
    IReadOnlyList<ComprovantesDoFormularioNaConvocacao> Comprovantes,
    IReadOnlySet<string> FormulariosComArquivoAlterado)
{
    /// <summary>Os itens cujo reenvio as pré-análises pediram, por formulário.</summary>
    internal IReadOnlyDictionary<string, ContagemDePedidos> Pedidos { get; init; } =
        new Dictionary<string, ContagemDePedidos>(StringComparer.Ordinal);

    /// <summary>Os formulários que não aceitam novo envio porque o cadastro está em análise.</summary>
    internal IReadOnlySet<string> EmAnalise { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Se a última conclusão de alguma pré-análise registrou parecer preliminar.</summary>
    internal bool TemParecerPreliminar { get; init; }

    /// <summary>Os formulários, dentre os pedidos, que a convocação já enviou.</summary>
    internal IEnumerable<FormularioDaChamada> Enviados(Guid convocacaoId, IEnumerable<FormularioDaChamada> pedidos) =>
        pedidos.Where(pedido => Situacoes.Any(s => s.ConvocacaoId == convocacaoId
            && s.FormularioCodigo == pedido.Formulario.Codigo.Valor && s.Situacao == SituacaoDoPreenchimento.Enviado));
}

/// <summary>O prazo de envio de um formulário da convocação e em que ponto ele está, para a lista e para a abertura.</summary>
internal static class ResumoDoFormularioDaConvocacao
{
    public static FormularioDaConvocacaoResumoDto De(
        Guid convocacaoId, FormularioDaChamada pedido, EnviosNoResumo envios, EnvioDasRespostas envio)
    {
        string codigo = pedido.Formulario.Codigo.Valor;
        SituacaoDoPreenchimentoDaConvocacao[] doFormulario = [.. envios.Situacoes.Where(s => s.FormularioCodigo == codigo)];
        SituacaoDoPreenchimentoDaConvocacao? desta = doFormulario.SingleOrDefault(s => s.ConvocacaoId == convocacaoId);
        bool jaEnviado = envios.Situacoes.Any(s => s.EnvioDe(codigo));
        ImpedimentoDoEnvioDto[] impedimentos = Impedimentos(convocacaoId, pedido, doFormulario, envio, envios.EmAnalise.Contains(codigo));
        DateTimeOffset agora = envio.Instante;
        ContagemDePedidos pedidos = envios.Pedidos.GetValueOrDefault(codigo);
        return new(codigo, pedido.Formulario.Titulo, pedido.Prazo.Inicio, pedido.Prazo.Fim,
            CodigoComRotulo<SituacaoDoPrazoDeEnvio>.De(PrazosDeEnvioDosFormularios.Situacao(pedido.Prazo, agora)),
            desta is null ? null : CodigoComRotulo<SituacaoDoPreenchimento>.De(desta.Situacao),
            desta?.EnviadoEm, jaEnviado, RascunhoDaConvocacao.Aceito(pedido.Prazo, jaEnviado, agora),
            envios.Comprovantes.SingleOrDefault(c => c.ConvocacaoId == convocacaoId && c.FormularioCodigo == codigo)?.Quantos,
            envios.FormulariosComArquivoAlterado.Contains(codigo), impedimentos.Length == 0, impedimentos,
            pedidos.Pedidos, pedidos.Abertos);
    }

    private static ImpedimentoDoEnvioDto[] Impedimentos(Guid convocacaoId, FormularioDaChamada pedido,
        SituacaoDoPreenchimentoDaConvocacao[] doFormulario, EnvioDasRespostas envio, bool emAnalise)
    {
        DomainError? emOutra = FormularioEnviadoEmOutraConvocacao.RecusaDoEnvio(
            convocacaoId, pedido.Formulario.Codigo.Valor, doFormulario);
        return [.. PreenchimentoDaConvocacao
            .RecusasDoEnvio(new(pedido.Prazo, envio.Instante, envio.Fuso) { CadastroEmAnalise = emAnalise }, emOutra)
            .Select(static recusa => new ImpedimentoDoEnvioDto(recusa.Error.Code, recusa.Error.Message))];
    }
}
