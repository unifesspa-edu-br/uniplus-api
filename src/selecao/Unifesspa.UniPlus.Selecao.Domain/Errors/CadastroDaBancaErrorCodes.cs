namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas do cadastro das bancas, mantido pela unidade que cuida delas.</summary>
public static class CadastroDaBancaErrorCodes
{
    /// <summary>O nome da banca não foi informado.</summary>
    public const string NomeObrigatorio = "CadastroDaBanca.NomeObrigatorio";

    /// <summary>O nome da banca é maior que o permitido.</summary>
    public const string NomeAcimaDoLimite = "CadastroDaBanca.NomeAcimaDoLimite";

    /// <summary>O local de trabalho da banca é maior que o permitido.</summary>
    public const string LocalAcimaDoLimite = "CadastroDaBanca.LocalAcimaDoLimite";

    /// <summary>
    /// Um período de trabalho não tem início ou término, termina antes de começar ou não diz a chamada como a fase pede: a partir de 1 na
    /// fase organizada em chamadas e nenhuma nas outras.
    /// </summary>
    public const string PeriodoDeTrabalhoInvalido = "CadastroDaBanca.PeriodoDeTrabalhoInvalido";

    /// <summary>Um período de trabalho novo ou alterado começa antes ou termina depois do período do cronograma.</summary>
    public const string PeriodoDeTrabalhoForaDoCronograma = "CadastroDaBanca.PeriodoDeTrabalhoForaDoCronograma";

    /// <summary>Dois períodos de trabalho da mesma banca coincidem em parte.</summary>
    public const string PeriodosDeTrabalhoSobrepostos = "CadastroDaBanca.PeriodosDeTrabalhoSobrepostos";

    /// <summary>
    /// Com os períodos informados, alguém atuaria em duas bancas da mesma análise no mesmo horário, ou uma delas ficaria sem períodos.
    /// </summary>
    public const string IntegranteComHorarioCoincidente = "CadastroDaBanca.IntegranteComHorarioCoincidente";

    /// <summary>A duração da entrevista não foi informada ou é menor que um minuto.</summary>
    public const string DuracaoDaEntrevistaInvalida = "CadastroDaBanca.DuracaoDaEntrevistaInvalida";

    /// <summary>A tolerância de atraso da pessoa candidata ou a da banca, informada para a entrevista, é menor que zero.</summary>
    public const string ToleranciaDeAtrasoInvalida = "CadastroDaBanca.ToleranciaDeAtrasoInvalida";

    /// <summary>A antecedência mínima informada para o aviso da entrevista é menor que zero.</summary>
    public const string AntecedenciaMinimaDeAvisoInvalida = "CadastroDaBanca.AntecedenciaMinimaDeAvisoInvalida";

    /// <summary>A banca foi encerrada e não aceita mais mudança.</summary>
    public const string BancaEncerrada = "CadastroDaBanca.BancaEncerrada";

    /// <summary>A análise só tem a banca que o edital declara, porque é a que importa as notas do INEP.</summary>
    public const string AnaliseNaoAceitaOutraBanca = "CadastroDaBanca.AnaliseNaoAceitaOutraBanca";

    /// <summary>As bancas da análise não declaram sessão, e por isso não há entrevista cujos parâmetros informar.</summary>
    public const string AnaliseSemEntrevista = "CadastroDaBanca.AnaliseSemEntrevista";

    /// <summary>A banca ainda tem pessoas sem resultado e não pode ser encerrada.</summary>
    public const string BancaComPendencias = "CadastroDaBanca.BancaComPendencias";

    /// <summary>A unidade não disse que revisão leu, e a mudança poderia desfazer a de outra pessoa sem que ela a visse.</summary>
    public const string RevisaoNaoInformada = "CadastroDaBanca.RevisaoNaoInformada";

    /// <summary>O cadastro da banca ou os parâmetros da entrevista mudaram depois que a unidade os leu.</summary>
    public const string Desatualizado = "CadastroDaBanca.Desatualizado";
}
