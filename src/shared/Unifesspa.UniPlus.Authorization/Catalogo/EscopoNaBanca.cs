namespace Unifesspa.UniPlus.Authorization.Catalogo;

/// <summary>
/// Até onde o contexto de um ato de banca precisa estar identificado: cada valor é um conjunto fechado de campos que a
/// permissão exige presentes.
/// </summary>
public enum EscopoNaBanca
{
    /// <summary>A permissão não usa este atalho: os campos, se houver, vêm de <c>EscopoContextoObrigatorio</c>.</summary>
    Nenhum = 0,

    /// <summary>Unidade, processo, fase e banca.</summary>
    Fase = 1,

    /// <summary>Unidade, processo, fase, etapa e banca.</summary>
    Etapa = 2,

    /// <summary>Unidade, processo, fase, etapa, banca e inscrição.</summary>
    InscricaoNaEtapa = 3,
}
