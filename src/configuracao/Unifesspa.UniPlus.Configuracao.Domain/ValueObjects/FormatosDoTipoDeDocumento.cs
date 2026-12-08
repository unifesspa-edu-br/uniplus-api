namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

public static class FormatosDoTipoDeDocumento
{
    public static (IReadOnlyList<FormatoDoTipoDeDocumento> Formatos, IReadOnlyList<FieldError> Recusas) Ler(IReadOnlyList<string> codigos)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        List<FormatoDoTipoDeDocumento> formatos = [];
        List<FieldError> recusas = codigos.Count == 0 ? [Recusa("", "Você informou uma lista de formatos vazia.")] : [];
        HashSet<string?> encontrados = new(StringComparer.Ordinal);
        for (int indice = 0; indice < codigos.Count; indice++)
        {
            LerItem(codigos[indice], indice, encontrados, formatos, recusas);
        }

        return (formatos, recusas);
    }

    private static void LerItem(string? codigo, int indice, HashSet<string?> encontrados, List<FormatoDoTipoDeDocumento> formatos, List<FieldError> recusas)
    {
        string campo = $"[{indice}]";
        if (CatalogoDe<FormatoDoTipoDeDocumento>.TentarObter(codigo, out FormatoDoTipoDeDocumento formato))
        {
            formatos.Add(formato);
        }
        else
        {
            recusas.Add(Recusa(campo, "Você informou um código de formato desconhecido."));
        }

        if (!encontrados.Add(codigo))
        {
            recusas.Add(Recusa(campo, "Você repetiu um código de formato."));
        }
    }

    private static FieldError Recusa(string campo, string mensagem) => new(campo, new DomainError(
        TipoDocumentoErrorCodes.FormatosAceitosInvalidos,
        $"{mensagem} As opções aceitas são: {string.Join(", ", CatalogoDe<FormatoDoTipoDeDocumento>.Todos().Select(static item => $"{item.Codigo} — {item.Rotulo}"))}."));

    public static bool EhTipoDeFoto(string? codigo) =>
        codigo is "FOTO_3X4" or "FOTO_FRENTE" or "FOTO_PERFIL_DIREITO" or "FOTO_PERFIL_ESQUERDO";
}
