namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// Uma regra de comprovação como o documento a enviou: o caminho dela na lista enviada, a exigência que cita, o grupo de repetição que
/// declara por si só e o grupo que vale para ela, próprio ou herdado da regra que a contém.
/// </summary>
/// <param name="Caminho">O caminho da regra na lista enviada, pela posição do documento.</param>
/// <param name="ExigenciaChave">A chave da exigência que a regra cita, quando é regra de documento.</param>
/// <param name="GrupoDeclarado">O grupo de repetição que a regra declara por si só, com o <see cref="string.Trim"/> aplicado.</param>
/// <param name="GrupoDaRepeticao">O grupo próprio ou o da regra que a contém, que vale para esta regra.</param>
internal sealed record RegraDeComprovacaoEnviada(string Caminho, string? ExigenciaChave, string? GrupoDeclarado, string? GrupoDaRepeticao);

/// <summary>
/// As regras de comprovação que o documento enviou, na ordem em que veio: a recusa de uma regra na leitura não a tira daqui, porque o
/// registro é do que foi enviado, não do que foi adotado. Responde às consultas da conferência de repetição pelo grupo.
/// </summary>
internal sealed record RegrasDeComprovacaoEnviadas
{
    private readonly IReadOnlyList<RegraDeComprovacaoEnviada> _regras;

    internal RegrasDeComprovacaoEnviadas(IReadOnlyList<RegraDeComprovacaoEnviada> regras) => _regras = regras;

    /// <summary>O registro vazio: a configuração já gravada não trouxe regras de comprovação.</summary>
    internal static RegrasDeComprovacaoEnviadas Nenhuma { get; } = new([]);

    /// <summary>As regras que declaram grupo por si só, na ordem em que o documento as enviou.</summary>
    internal IReadOnlyList<RegraDeComprovacaoEnviada> QueDeclaramGrupo => [.. _regras.Where(static regra => regra.GrupoDeclarado is not null)];

    /// <summary>Se alguma regra enviada cita a chave dada.</summary>
    internal bool AlgumaCita(string chave) => _regras.Any(regra => string.Equals(regra.ExigenciaChave, chave, StringComparison.Ordinal));

    /// <summary>
    /// O grupo de repetição que vale para a chave citada, pela primeira regra que a cita; nulo quando a cadeia não declara grupo.
    /// </summary>
    internal string? GrupoDaChave(string chave) =>
        _regras.FirstOrDefault(regra => string.Equals(regra.ExigenciaChave, chave, StringComparison.Ordinal))?.GrupoDaRepeticao;

    /// <summary>O registro dos blocos reunidos, com as regras de cada bloco na ordem em que os blocos vêm.</summary>
    internal static RegrasDeComprovacaoEnviadas Reunir(IEnumerable<RegrasDeComprovacaoEnviadas> blocos) =>
        new([.. blocos.SelectMany(static bloco => bloco._regras)]);
}
