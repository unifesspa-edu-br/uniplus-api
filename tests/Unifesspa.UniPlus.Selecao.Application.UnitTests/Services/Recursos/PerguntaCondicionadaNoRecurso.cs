namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Acrescenta ao formulário do recurso uma pergunta de sim ou não e outra, facultativa, que só aparece quando a resposta é sim.</summary>
internal static class PerguntaCondicionadaNoRecurso
{
    internal const string QuerDetalhar = "QUER_DETALHAR_RECURSO";
    internal const string Detalhe = "DETALHE_RECURSO";

    internal static ColetaDeclarada Acrescentar(ColetaDeclarada coleta)
    {
        DadoColetado justificativa = coleta.Campos.Single(static campo => campo.DadoCodigo == CenarioDoRecurso.Justificativa);
        FormularioProcesso formulario = coleta.Formularios.Single(static formulario => formulario.Codigo.Valor == CenarioDoRecurso.Formulario);
        DadoColetado querDetalhar = Facultativa(QuerDetalhar, 2, justificativa.PaginaCodigo, formulario).DoTipo(TipoDeCampo.SimOuNao).Construir();
        DadoColetado detalhe = Facultativa(Detalhe, 3, justificativa.PaginaCodigo, formulario).DeTexto("LIVRE")
            .ExibidoQuando(ExibicaoDeTeste.Quando(QuerDetalhar, Operador.Igual, true)).Construir();

        return ColetaDeclarada.ComOpcoesDosDados(
            coleta.OpcoesDosDados, [.. coleta.Campos, querDetalhar, detalhe], coleta.GruposColetados, coleta.Formularios,
            coleta.TermosExigidos, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
    }

    private static DadoColetadoDeTeste Facultativa(string codigo, int ordem, string? pagina, FormularioProcesso formulario) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).ComRotulo(codigo).ComObrigatoriedade(Obrigatoriedade.Nunca)
            .NaSecao(pagina).NoFormulario(formulario);
}
