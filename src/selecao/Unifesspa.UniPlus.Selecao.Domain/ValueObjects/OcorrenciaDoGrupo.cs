namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Respostas de um registro de grupo do formulário usado na comprovação.</summary>
/// <param name="OcorrenciaId">Identificador estável do registro.</param>
/// <param name="Atributos">Dados resolvidos do registro.</param>
public sealed record OcorrenciaDoGrupo(string OcorrenciaId, IReadOnlyDictionary<string, DadoResolvido> Atributos)
{
    /// <summary>Os dados da pessoa candidata com os do registro, que prevalecem quando o código é o mesmo.</summary>
    internal Dictionary<string, DadoResolvido> ComOsDadosDaPessoa(IReadOnlyDictionary<string, DadoResolvido> dados)
    {
        Dictionary<string, DadoResolvido> mesclados = new(dados, StringComparer.Ordinal);
        foreach (KeyValuePair<string, DadoResolvido> atributo in Atributos)
        {
            mesclados[atributo.Key] = atributo.Value;
        }
        return mesclados;
    }
}
