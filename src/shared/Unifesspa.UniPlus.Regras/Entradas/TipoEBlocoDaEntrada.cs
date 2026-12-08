namespace Unifesspa.UniPlus.Regras.Entradas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// O tipo e o bloco de sistema que o pedido informou para uma página do formulário: a única leitura deles, no processo e
/// no modelo. A mensagem do código desconhecido lista os códigos aceitos sem repetir o valor recebido.
/// </summary>
public static class TipoEBlocoDaEntrada
{
    /// <summary>O tipo do código informado, ou a recusa de domínio quando ele falta ou não é um dos aceitos.</summary>
    public static Result<TipoPaginaFormulario> LerTipo(string? codigo) =>
        CatalogoDe<TipoPaginaFormulario>.TentarObter(codigo, out TipoPaginaFormulario tipo)
            ? Result<TipoPaginaFormulario>.Success(tipo)
            : Result<TipoPaginaFormulario>.Failure(new DomainError(
                EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio,
                $"A página é uma seção ou um bloco de sistema. Os tipos aceitos são {CodigosAceitos<TipoPaginaFormulario>()}."));

    /// <summary>O bloco do código informado; o código ausente é a página sem bloco, e o desconhecido é recusado.</summary>
    public static Result<BlocoSistema?> LerBloco(string? codigo)
    {
        if (codigo is null)
        {
            return Result<BlocoSistema?>.Success(null);
        }

        return CatalogoDe<BlocoSistema>.TentarObter(codigo, out BlocoSistema bloco)
            ? Result<BlocoSistema?>.Success(bloco)
            : Result<BlocoSistema?>.Failure(new DomainError(
                EstruturaFormularioErrorCodes.BlocoNaoAdmitido,
                $"O bloco de sistema não é reconhecido. Os blocos aceitos são {CodigosAceitos<BlocoSistema>()}."));
    }

    /// <summary>Reconhece os dados da página necessários à estrutura.</summary>
    public static PaginaLidaNaEstrutura PaginaNaEstrutura(string? codigo, int? ordem, string? tipoTexto, string? blocoTexto)
    {
        Result<TipoPaginaFormulario> tipo = LerTipo(tipoTexto);
        Result<BlocoSistema?> bloco = LerBloco(blocoTexto);
        return PaginaLidaNaEstrutura.DaEntrada(codigo, ordem,
            tipo.IsSuccess && bloco.IsSuccess ? tipo.Value : null, bloco.IsSuccess ? bloco.Value : null);
    }

    private static string CodigosAceitos<TEnum>()
        where TEnum : struct, Enum =>
        string.Join(", ", CatalogoDe<TEnum>.Todos().Select(static d => d.Codigo));
}
