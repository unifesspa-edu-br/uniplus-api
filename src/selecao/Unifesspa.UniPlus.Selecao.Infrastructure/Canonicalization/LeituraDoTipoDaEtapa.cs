namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Leitura do snapshot de tipo aninhado em cada item de <c>etapas</c>.
/// </summary>
/// <remarks>
/// Tem o mesmo formato do bloco de topo <c>tipoProcesso</c>, mas, diferente daquele (só forma, nunca
/// reidratado: o tipo do processo não muda ao reidratar uma versão), o valor lido aqui é efetivamente usado
/// para reconstruir a identidade de tipo da etapa. Um envelope adulterado com <c>origemId</c>, <c>codigo</c>
/// ou <c>nome</c> vazio ou acima do limite é recusado como malformado pela própria factory do VO, nunca
/// reidratado.
/// </remarks>
internal static class LeituraDoTipoDaEtapa
{
    internal static TipoEtapaSnapshot? Ler(LeitorEnvelope leitor, JsonObject item, string path)
    {
        if (leitor.Falhou)
        {
            return null;
        }

        JsonObject tipo = leitor.Objeto(item, "tipoEtapa", path);
        return leitor.Falhou ? null : LerSnapshot(leitor, tipo, $"{path}.tipoEtapa");
    }

    private static TipoEtapaSnapshot? LerSnapshot(LeitorEnvelope leitor, JsonObject tipo, string tipoPath)
    {
        leitor.ExigirChaves(tipo, tipoPath, ChavesDoTipo(leitor.SchemaVersion));
        Guid origemId = leitor.Identificador(tipo, "origemId", tipoPath);
        string codigo = leitor.TextoNaoVazio(tipo, "codigo", tipoPath, LimitesDoEnvelope.TipoEtapaCodigo);
        string nome = leitor.TextoNaoVazio(tipo, "nome", tipoPath, LimitesDoEnvelope.TipoEtapaNome);
        Sinalizadores sinalizadores = new(
            leitor.Booleano(tipo, "admitePontuacao", tipoPath),
            leitor.Booleano(tipo, "admiteEliminacao", tipoPath),
            leitor.Booleano(tipo, "notaDeOrigemNoEnem", tipoPath),
            leitor.Booleano(tipo, "exigeCorrecaoIndependente", tipoPath),
            LerAdmiteConferencia(leitor, tipo, tipoPath));
        return leitor.Falhou ? null : Criar(leitor, origemId, codigo, nome, sinalizadores, tipoPath);
    }

    /// <summary>Na 0.0.60 a chave é obrigatória; na 0.0.59 é proibida e o tipo é lido como não admitindo conferência.</summary>
    private static string[] ChavesDoTipo(string versao) =>
        GuardaAdmiteConferencia(versao) ? [.. ChavesAnteriores, "admiteConferencia"] : ChavesAnteriores;

    private static bool GuardaAdmiteConferencia(string versao) => !string.Equals(versao, "0.0.59", StringComparison.Ordinal);

    private static bool LerAdmiteConferencia(LeitorEnvelope leitor, JsonObject tipo, string tipoPath) =>
        GuardaAdmiteConferencia(leitor.SchemaVersion) && leitor.Booleano(tipo, "admiteConferencia", tipoPath);

    private static readonly string[] ChavesAnteriores =
        ["origemId", "codigo", "nome", "admitePontuacao", "admiteEliminacao", "notaDeOrigemNoEnem", "exigeCorrecaoIndependente"];

    private static TipoEtapaSnapshot? Criar(LeitorEnvelope leitor, Guid origemId, string codigo, string nome, Sinalizadores sinalizadores, string tipoPath)
    {
        Result<TipoEtapaSnapshot> resultado = TipoEtapaSnapshot.CriarComCaracteristicas(
            origemId, codigo, nome, new(
                sinalizadores.AdmitePontuacao, sinalizadores.AdmiteEliminacao, sinalizadores.NotaDeOrigemNoEnem,
                sinalizadores.ExigeCorrecaoIndependente, sinalizadores.AdmiteConferencia));
        return resultado.IsFailure ? leitor.Propagar<TipoEtapaSnapshot>(resultado.Errors, tipoPath) : resultado.Value;
    }

    private readonly record struct Sinalizadores(
        bool AdmitePontuacao, bool AdmiteEliminacao, bool NotaDeOrigemNoEnem, bool ExigeCorrecaoIndependente, bool AdmiteConferencia);
}
