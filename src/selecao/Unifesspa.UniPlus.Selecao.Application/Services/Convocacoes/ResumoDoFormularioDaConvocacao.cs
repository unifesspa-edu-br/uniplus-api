namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Enums;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>O que a inscrição já enviou, visto de uma convocação, para o resumo dos formulários dela.</summary>
/// <param name="Situacoes">A situação de cada formulário em todas as convocações da inscrição.</param>
/// <param name="Comprovantes">Quantos comprovantes cada formulário emitiu em cada convocação.</param>
/// <param name="FormulariosComArquivoAlterado">Os que têm, nesta convocação, arquivo mudado depois do envio.</param>
internal sealed record EnviosNoResumo(
    IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> Situacoes,
    IReadOnlyList<ComprovantesDoFormularioNaConvocacao> Comprovantes,
    IReadOnlySet<string> FormulariosComArquivoAlterado);

/// <summary>O prazo de envio de um formulário da convocação e em que ponto ele está, para a lista e para a abertura.</summary>
internal static class ResumoDoFormularioDaConvocacao
{
    public static FormularioDaConvocacaoResumoDto De(
        Guid convocacaoId, FormularioDaChamada pedido, EnviosNoResumo envios, DateTimeOffset agora)
    {
        string codigo = pedido.Formulario.Codigo.Valor;
        SituacaoDoPreenchimentoDaConvocacao[] doFormulario = [.. envios.Situacoes.Where(s => s.FormularioCodigo == codigo)];
        SituacaoDoPreenchimentoDaConvocacao? desta = doFormulario.SingleOrDefault(s => s.ConvocacaoId == convocacaoId);
        bool jaEnviado = doFormulario.Any(static s => s.Situacao == SituacaoDoPreenchimento.Enviado);
        return new(codigo, pedido.Formulario.Titulo, pedido.Prazo.Inicio, pedido.Prazo.Fim,
            CodigoComRotulo<SituacaoDoPrazoDeEnvio>.De(PrazosDeEnvioDosFormularios.Situacao(pedido.Prazo, agora)),
            desta is null ? null : CodigoComRotulo<SituacaoDoPreenchimento>.De(desta.Situacao),
            desta?.EnviadoEm, jaEnviado, RascunhoDaConvocacao.Aceito(pedido.Prazo, jaEnviado, agora),
            envios.Comprovantes.SingleOrDefault(c => c.ConvocacaoId == convocacaoId && c.FormularioCodigo == codigo)?.Quantos,
            envios.FormulariosComArquivoAlterado.Contains(codigo));
    }
}
