namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas do cadastro das bancas, mantido pela unidade responsável pela fase.</summary>
public static class CadastroDaBancaErrorCodes
{
    /// <summary>O nome da banca não foi informado.</summary>
    public const string NomeObrigatorio = "CadastroDaBanca.NomeObrigatorio";

    /// <summary>O nome da banca é maior que o permitido.</summary>
    public const string NomeAcimaDoLimite = "CadastroDaBanca.NomeAcimaDoLimite";

    /// <summary>O local de trabalho da banca é maior que o permitido.</summary>
    public const string LocalAcimaDoLimite = "CadastroDaBanca.LocalAcimaDoLimite";

    /// <summary>Um período de trabalho não tem início ou término, termina antes de começar ou cita uma chamada que não existe.</summary>
    public const string PeriodoDeTrabalhoInvalido = "CadastroDaBanca.PeriodoDeTrabalhoInvalido";

    /// <summary>Dois períodos de trabalho da mesma banca coincidem em parte.</summary>
    public const string PeriodosDeTrabalhoSobrepostos = "CadastroDaBanca.PeriodosDeTrabalhoSobrepostos";

    /// <summary>A duração da entrevista não foi informada ou é menor que um minuto.</summary>
    public const string DuracaoDaEntrevistaInvalida = "CadastroDaBanca.DuracaoDaEntrevistaInvalida";

    /// <summary>A banca foi encerrada e não aceita mais mudança.</summary>
    public const string BancaEncerrada = "CadastroDaBanca.BancaEncerrada";
}
