namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// O titular do comprovante: o nome civil e o nome social vêm das respostas do envio, e o nome social só aparece quando o
/// candidato optou por ele. Os três dados do nome ficam no cartão do titular e fora das seções, para não aparecerem duas vezes.
/// </summary>
internal static class CandidatoDoComprovante
{
    public static CandidatoDoComprovanteDto De(InsumosDoComprovante insumos)
    {
        IReadOnlyDictionary<string, JsonElement> respostas = insumos.Respostas;
        bool usaNomeSocial = PreferenciaDoNome.DesejaNomeSocial(respostas);

        return new CandidatoDoComprovanteDto(
            PreferenciaDoNome.NomeCivil(respostas) ?? string.Empty,
            usaNomeSocial ? PreferenciaDoNome.NomeSocial(respostas) : null,
            usaNomeSocial,
            insumos.Inscricao.Titular.Cpf.Mascarado,
            insumos.Visao == VisaoDoComprovante.Titular ? insumos.Inscricao.Titular.Cpf.Valor : null);
    }

    /// <summary>As respostas sem os dados do nome, que o cartão do titular já mostra.</summary>
    public static Dictionary<string, JsonElement> SemOsDadosDoNome(IReadOnlyDictionary<string, JsonElement> respostas) =>
        respostas.Where(static r => !PreferenciaDoNome.DadosDoNome.Contains(r.Key)).ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);

}
