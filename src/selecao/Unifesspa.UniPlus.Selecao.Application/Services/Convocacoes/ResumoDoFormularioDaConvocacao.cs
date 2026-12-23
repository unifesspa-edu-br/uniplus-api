namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Enums;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>O prazo de envio de um formulário da convocação e em que ponto ele está, para a lista e para a abertura.</summary>
internal static class ResumoDoFormularioDaConvocacao
{
    public static FormularioDaConvocacaoResumoDto De(
        Guid convocacaoId, FormularioDaChamada pedido, IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes, DateTimeOffset agora)
    {
        string codigo = pedido.Formulario.Codigo.Valor;
        SituacaoDoPreenchimentoDaConvocacao[] doFormulario = [.. situacoes.Where(s => s.FormularioCodigo == codigo)];
        SituacaoDoPreenchimentoDaConvocacao? desta = doFormulario.SingleOrDefault(s => s.ConvocacaoId == convocacaoId);
        bool jaEnviado = doFormulario.Any(static s => s.Situacao == SituacaoDoPreenchimento.Enviado);
        return new(codigo, pedido.Formulario.Titulo, pedido.Prazo.Inicio, pedido.Prazo.Fim,
            CodigoComRotulo<SituacaoDoPrazoDeEnvio>.De(PrazosDeEnvioDosFormularios.Situacao(pedido.Prazo, agora)),
            desta is null ? null : CodigoComRotulo<SituacaoDoPreenchimento>.De(desta.Situacao),
            desta?.EnviadoEm, jaEnviado, RascunhoDaConvocacao.Aceito(pedido.Prazo, jaEnviado, agora));
    }
}
