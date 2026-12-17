namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

public static class OfertaCursoErrorCodes
{
    // Referências obrigatórias (existência viva checada pelo handler).
    public const string CursoInexistenteOuRemovido = "OfertaCurso.CursoInexistenteOuRemovido";
    public const string LocalOfertaInexistenteOuRemovido = "OfertaCurso.LocalOfertaInexistenteOuRemovido";
    public const string UnidadeOfertanteInexistente = "OfertaCurso.UnidadeOfertanteInexistente";

    // Value object UnidadeOfertante (snapshot-copy, ADR-0061).
    public const string UnidadeOfertanteOrigemObrigatoria = "OfertaCurso.UnidadeOfertanteOrigemObrigatoria";
    public const string UnidadeOfertanteSiglaObrigatoria = "OfertaCurso.UnidadeOfertanteSiglaObrigatoria";
    public const string UnidadeOfertanteSiglaTamanho = "OfertaCurso.UnidadeOfertanteSiglaTamanho";
    public const string UnidadeOfertanteNomeObrigatorio = "OfertaCurso.UnidadeOfertanteNomeObrigatorio";
    public const string UnidadeOfertanteNomeTamanho = "OfertaCurso.UnidadeOfertanteNomeTamanho";
    public const string UnidadeOfertanteTipoObrigatorio = "OfertaCurso.UnidadeOfertanteTipoObrigatorio";
    public const string UnidadeOfertanteTipoTamanho = "OfertaCurso.UnidadeOfertanteTipoTamanho";

    // Domínios fechados dos enums (tokens UPPER_SNAKE).
    public const string ProgramaDeOfertaInvalido = "OfertaCurso.ProgramaDeOfertaInvalido";
    public const string FormatoPedagogicoInvalido = "OfertaCurso.FormatoPedagogicoInvalido";
    public const string TurnoInvalido = "OfertaCurso.TurnoInvalido";
    public const string RegimeDeTurnoInvalido = "OfertaCurso.RegimeDeTurnoInvalido";
    public const string RegimeDeFuncionamentoInvalido = "OfertaCurso.RegimeDeFuncionamentoInvalido";

    // Regime de turno e turnos (UNI-REQ-0137).
    public const string RegimeDeTurnoObrigatorio = "OfertaCurso.RegimeDeTurnoObrigatorio";
    public const string TurnosObrigatorios = "OfertaCurso.TurnosObrigatorios";
    public const string TurnoRepetido = "OfertaCurso.TurnoRepetido";
    public const string CardinalidadeTurnosIncompativelComRegime = "OfertaCurso.CardinalidadeTurnosIncompativelComRegime";

    // Regime de funcionamento (UNI-REQ-0138).
    public const string RegimeDeFuncionamentoObrigatorio = "OfertaCurso.RegimeDeFuncionamentoObrigatorio";
    public const string RegimeDeFuncionamentoIncompativelComRegimeDeTurno = "OfertaCurso.RegimeDeFuncionamentoIncompativelComRegimeDeTurno";

    // Invariantes de coerência.
    public const string BaseLegalObrigatoriaParaProgramaNaoRegular = "OfertaCurso.BaseLegalObrigatoriaParaProgramaNaoRegular";
    public const string VagasAnuaisNegativas = "OfertaCurso.VagasAnuaisNegativas";

    // A alteração das vagas anuais não pode ficar abaixo da soma das turmas de ingresso de algum ano.
    public const string VagasAnuaisAbaixoDasTurmas = "OfertaCurso.VagasAnuaisAbaixoDasTurmas";

    // Tamanhos dos campos textuais opcionais.
    public const string CodigoEmecTamanho = "OfertaCurso.CodigoEmecTamanho";
    public const string CodigoNoSistemaAcademicoTamanho = "OfertaCurso.CodigoNoSistemaAcademicoTamanho";
    public const string IdentificadorDoCursoTamanho = "OfertaCurso.IdentificadorDoCursoTamanho";
    public const string BaseLegalTamanho = "OfertaCurso.BaseLegalTamanho";
    public const string AtoAutorizacaoMecTamanho = "OfertaCurso.AtoAutorizacaoMecTamanho";

    public const string RemocaoBloqueadaPorProcessoSeletivo = "OfertaCurso.RemocaoBloqueadaPorProcessoSeletivo";
    public const string NaoEncontrada = "OfertaCurso.NaoEncontrada";

    // Código da oferta, informado pela gestão e único entre as ofertas vivas.
    public const string CodigoObrigatorio = "OfertaCurso.CodigoObrigatorio";
    public const string CodigoFormatoInvalido = "OfertaCurso.CodigoFormatoInvalido";
    public const string CodigoJaEmUso = "OfertaCurso.CodigoJaEmUso";
}
