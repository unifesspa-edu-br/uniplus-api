namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Text.Json;

using Kernel.Results;

/// <summary>
/// As respostas em que o envio se confere: o corpo recebido, o estado que SERÁ persistido (o gravado mesclado com o
/// recebido, nunca só o delta desta chamada) e as recusas, que se acumulam ao longo da conferência.
/// </summary>
public sealed record RespostasDoEnvio(CorpoDoRascunho Recebido, CorpoDoRascunho Mesclado, List<FieldError> Recusas)
{
    /// <summary>Como as recusas chamam o que se envia.</summary>
    public OQueSeEnvia Envio { get; init; } = OQueSeEnvia.Inscricao;

    /// <summary>Os campos já recusados, que não se conferem de novo no Geo.</summary>
    public HashSet<string> CamposRecusados => [.. Recusas.Select(static r => r.Field).OfType<string>()];

    public Dictionary<string, JsonElement> Conferiveis
    {
        get
        {
            HashSet<string> recusados = CamposRecusados;
            return Mesclado.Respostas.Where(r => !recusados.Contains(r.Key)).ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);
        }
    }
}
