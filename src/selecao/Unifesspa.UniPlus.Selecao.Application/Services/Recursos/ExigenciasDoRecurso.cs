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
        RegrasDeComprovacaoDaVersao regras = RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(
            [.. exigencias.RegrasDeComprovacao.Where(static regra => regra.RegraQueContemId is null)]);

        return
        [
            .. exigencias.DocumentosExigidos.Where(documento => documento.FormularioCodigo == resultado.Formulario.Codigo
                && ExigenciaDaInscricao.Localizar(regras, documento.Id) is { GrupoRepetido: null }),
        ];
    }

    internal static DocumentoExigido? Localizar(ResultadoRecorrivel resultado, Guid exigenciaId) =>
        Aceitas(resultado).SingleOrDefault(documento => documento.Id == exigenciaId);

    /// <summary>A chave da fase em que o documento é exigido.</summary>
    /// <summary>
    /// O nome que a versão do edital dá ao documento exigido, seja ou não do formulário do recurso: o arquivo retirado já não tem o
    /// documento que guardava o nome.
    /// </summary>
    internal static string NomeDoDocumento(ResultadoRecorrivel resultado, Guid exigenciaId) =>
        resultado.Envelope.Configuracao.Exigencias.DocumentosExigidos.Single(documento => documento.Id == exigenciaId).TipoDocumentoNome;

    internal static string FaseDe(ResultadoRecorrivel resultado, DocumentoExigido exigencia) => resultado.Envelope.Configuracao.Cronograma.CronogramaFases
        .Single(fase => fase.Id == exigencia.ExigidoNaFaseId).Chave.Valor;
}
