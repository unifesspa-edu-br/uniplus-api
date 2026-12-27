namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os documentos que o formulário do recurso aceita, na versão do edital que rege o prazo.</summary>
internal static class ExigenciasDoRecurso
{
    /// <summary>As exigências do formulário do recurso. A que se repete por pessoa da família não é aceita no recurso.</summary>
    internal static IReadOnlyList<DocumentoExigido> Aceitas(ResultadoRecorrivel resultado)
    {
        ExigenciasDeclaradas exigencias = resultado.Envelope.Configuracao.Exigencias;
        RegrasDeComprovacaoDaVersao regras = RegrasDe(exigencias);

        return
        [
            .. exigencias.DocumentosExigidos.Where(documento => documento.FormularioCodigo == resultado.Formulario.Codigo
                && ExigenciaDaInscricao.Localizar(regras, documento.Id) is { GrupoRepetido: null }),
        ];
    }

    internal static DocumentoExigido? Localizar(ResultadoRecorrivel resultado, Guid exigenciaId) =>
        Aceitas(resultado).SingleOrDefault(documento => documento.Id == exigenciaId);

    /// <summary>A fase em que o formulário do recurso é respondido; os documentos do recurso ficam todos nela.</summary>
    internal static string FaseDoFormulario(ResultadoRecorrivel resultado) => resultado.Envelope.Configuracao.Cronograma.CronogramaFases
        .Single(fase => fase.Id == resultado.Formulario.FaseId).Chave.Valor;

    internal static RegrasDeComprovacaoDaVersao RegrasDe(ExigenciasDeclaradas exigencias) =>
        RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(
            [.. exigencias.RegrasDeComprovacao.Where(static regra => regra.RegraQueContemId is null)]);
}
