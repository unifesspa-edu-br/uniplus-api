namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Leitura do bloco do número de opções de curso.</summary>
internal static class LeituraDasOpcoesDeCurso
{
    /// <summary>
    /// Lê o bloco do número de opções de curso. O intervalo é o mesmo que o agregado exige ao
    /// declará-lo: um envelope adulterado com outro valor é malformado, e não reidratado como se o
    /// domínio o aceitasse.
    /// </summary>
    internal static OpcoesDeCursoDoProcesso Ler(LeitorEnvelope leitor, JsonObject payload)
    {
        JsonObject bloco = leitor.Objeto(payload, "opcoesDeCurso", "$");
        leitor.ExigirChaves(bloco, "opcoesDeCurso", "numero", "indicaCursoDaListaDeEspera");
        int numero = leitor.Inteiro(bloco, "numero", "opcoesDeCurso");

        bool indica = leitor.Booleano(bloco, "indicaCursoDaListaDeEspera", "opcoesDeCurso");

        return new(leitor.Falhou ? null : DentroDoIntervalo(leitor, numero), indica);
    }

    private static int? DentroDoIntervalo(LeitorEnvelope leitor, int numero) =>
        numero is >= 1 and <= ProcessoSeletivo.MaximoDeOpcoesDeCurso
            ? numero
            : leitor.Propagar<int?>(new DomainError(
                ErrosCodecEnvelope.EnvelopeMalformado,
                $"'opcoesDeCurso.numero' congelado deve ser 1 ou {ProcessoSeletivo.MaximoDeOpcoesDeCurso}."));
}
