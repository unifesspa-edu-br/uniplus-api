namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;

/// <summary>
/// A forma da versão de termo que um termo exigido do modelo cita: o termo e a versão dele são obrigatórios. O que falta é
/// recusado como obrigatório, cada um no seu campo, sem trocar o ausente por um identificador vazio; o informado que não
/// existe no catálogo é recusado depois, como não encontrado.
/// </summary>
internal static class VersaoDoTermoLida
{
    /// <summary>As recusas do termo e da versão omitidos ou nulos, nos campos da exigência cujo caminho é <paramref name="campo"/>.</summary>
    public static IEnumerable<FieldError> Recusas(VersaoDoTermoInput? versao, string campo)
    {
        string caminho = $"{campo}.{TermoExigidoInput.CaminhoDoTermo}";
        if (versao?.TermoId is null)
        {
            yield return Obrigatorio($"{caminho}.termoId", "Informe o termo exigido.");
        }

        if (versao?.VersaoId is null)
        {
            yield return Obrigatorio($"{caminho}.versaoId", "Informe a versão do termo exigido.");
        }
    }

    private static FieldError Obrigatorio(string campo, string mensagem) =>
        new(campo, new DomainError(CodigosDeValidacao.Obrigatorio, mensagem));
}
