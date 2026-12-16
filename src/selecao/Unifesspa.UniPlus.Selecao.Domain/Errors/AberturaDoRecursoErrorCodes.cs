namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Código de erro da abertura do recurso, o mesmo para o recurso da fase e o da etapa.</summary>
public static class AberturaDoRecursoErrorCodes
{
    /// <summary>A forma de abertura declarada no recurso não é uma opção conhecida.</summary>
    public const string FormaDeAberturaDesconhecida = "Recurso.FormaDeAberturaDesconhecida";
    /// <summary>O resultado preliminar por banca não indica bancas que publicam.</summary>
    public const string PreliminarPorBancaSemBancasQuePublicam = "Recurso.PreliminarPorBancaSemBancasQuePublicam";

    /// <summary>O definitivo indica bancas diferentes das do resultado preliminar.</summary>
    public const string DefinitivoComBancasDiferentesDoPreliminar = "Recurso.DefinitivoComBancasDiferentesDoPreliminar";
}
