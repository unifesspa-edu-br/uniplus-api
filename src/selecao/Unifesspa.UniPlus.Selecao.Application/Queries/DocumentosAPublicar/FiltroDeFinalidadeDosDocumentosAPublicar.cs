namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;

using Domain.Enums;
using Domain.Services;

using Unifesspa.UniPlus.Application.Abstractions.Consultas;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Lê o filtro de finalidade da listagem: sem finalidade a consulta não filtra, e o código que o enum não conhece ou
/// que é só do sistema é recusado sem repetir o valor recebido.
/// </summary>
public static class FiltroDeFinalidadeDosDocumentosAPublicar
{
    public const string CodigoDeErro = "DocumentoAPublicar.FiltroDeFinalidadeInvalido";

    public static Result<FinalidadeDoDocumento?> Ler(string? finalidade)
    {
        DomainError invalida = new(CodigoDeErro, "Finalidade inválida. Use a de um documento enviado: edital, anexo do edital ou documento de ato.");
        Result<FinalidadeDoDocumento?> lida = FiltroPorCodigoPedido.Ler<FinalidadeDoDocumento>(finalidade, invalida);
        return lida is { IsSuccess: true, Value: { } informada } && !FinalidadesDeDocumento.AceitaNasRotasDeDocumentosAPublicar(informada)
            ? Result<FinalidadeDoDocumento?>.Failure(invalida)
            : lida;
    }
}
