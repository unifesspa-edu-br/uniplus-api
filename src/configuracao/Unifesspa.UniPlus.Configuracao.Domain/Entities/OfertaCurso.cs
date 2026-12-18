namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Oferta de Curso — a instância <b>regulatória</b> da oferta acadêmica
/// (ADR-0066): liga um <see cref="Curso"/> (matriz
/// curricular pura) a um <see cref="LocalOferta"/> e à unidade ofertante
/// (instituto/faculdade, snapshot-copy — ADR-0061), carregando os atributos
/// que variam por campus: código da oferta, código e-MEC, código no sistema acadêmico,
/// programa, formato pedagógico, regime de funcionamento, regime de turno e
/// turnos, teto de vagas e-MEC e base legal.
/// O mesmo curso tem ofertas distintas por campus, com códigos e-MEC diferentes.
/// </summary>
/// <remarks>
/// <para><see cref="CursoId"/>, <see cref="LocalOfertaId"/> e
/// <see cref="UnidadeOfertante"/> são <b>imutáveis</b> pós-criação: mudar
/// curso×local×unidade não é editar a oferta, é <i>outra</i> oferta —
/// <see cref="Atualizar"/> não os recebe nem os altera. A unidade ofertante é
/// snapshot-copy (ADR-0061): congelada da Unidade viva no ato da criação, sem FK.</para>
/// <para><see cref="VagasAnuaisAutorizadas"/> é o teto autorizado no e-MEC —
/// <b>não</b> são as vagas de um certame (essas pertencem ao edital, módulo
/// Seleção). A <see cref="BaseLegal"/> é obrigatória quando
/// <see cref="ProgramaDeOferta"/> ≠ <see cref="Enums.ProgramaDeOferta.Regular"/>
/// (guard revalidado na criação E na atualização — ex.: transição
/// Regular→Parfor sem base legal é rejeitada).</para>
/// <para><see cref="RegimeDeTurno"/> e <see cref="Turnos"/> são obrigatórios em
/// <b>todo</b> formato pedagógico, a distância inclusive (UNI-REQ-0137,
/// ADR-0126): <c>REGULAR</c> exige exatamente um turno e <c>INTEGRAL</c>,
/// exatamente dois distintos. O regime é declarado pelo chamador e conferido
/// contra a coleção — dois turnos sob <c>REGULAR</c> é recusa, não promoção
/// silenciosa a <c>INTEGRAL</c>. A leitura devolve os turnos em ordem canônica
/// (matutino, vespertino, noturno), qualquer que tenha sido a ordem de entrada.</para>
/// <para><see cref="RegimeDeFuncionamento"/> é dimensão <b>própria</b> e também
/// obrigatória (UNI-REQ-0138, ADR-0128): <c>INTENSIVO</c>,
/// <c>EXTENSIVO</c> e <c>ALTERNANCIA_PEDAGOGICA</c>,
/// declarado e nunca inferido da quantidade de turnos, do regime de turno, do
/// formato pedagógico ou do programa. A única compatibilidade entre as duas
/// dimensões é que <c>INTENSIVO</c> exige regime de turno <c>INTEGRAL</c>;
/// <c>EXTENSIVO</c> e <c>ALTERNANCIA_PEDAGOGICA</c> aceitam ambos.
/// A combinação incompatível é recusada — nenhuma
/// das duas dimensões é convertida para acomodar a outra.</para>
/// <para>Não há chave natural única entre ofertas vivas — a repetição
/// curso×local×unidade é admitida (ex.: turnos ou programas distintos). A
/// remoção é lógica e é recusada quando um processo seletivo não excluído cita
/// a oferta. Dado institucional sem PII (LGPD inaplicável).</para>
/// </remarks>
public sealed class OfertaCurso : SoftDeletableEntity, IAuditableEntity
{
    /// <summary>
    /// Código informado pela gestão, com que o edital e o documento de configuração citam a oferta; único entre as ofertas
    /// vivas (a conferência é do handler e o índice do banco decide a corrida) e editável — a identidade é o <c>Id</c>.
    /// </summary>
    public string Codigo { get; private set; } = string.Empty;

    public Guid CursoId { get; private set; }
    public Guid LocalOfertaId { get; private set; }

    /// <summary>Snapshot-copy da unidade ofertante (ADR-0061) — imutável pós-criação.</summary>
    public UnidadeOfertante UnidadeOfertante { get; private set; } = null!;

    private List<TurnoOferta> _turnos = [];
    private readonly List<TurmaDeIngresso> _turmasDeIngresso = [];

    public IReadOnlyList<TurmaDeIngresso> TurmasDeIngresso => _turmasDeIngresso.AsReadOnly();

    public ProgramaDeOferta ProgramaDeOferta { get; private set; }
    public FormatoPedagogico FormatoPedagogico { get; private set; }

    /// <summary>
    /// Regime de funcionamento declarado — obrigatório, independente do
    /// <see cref="RegimeDeTurno"/>. <c>INTENSIVO</c> exige regime de turno
    /// <c>INTEGRAL</c>; <c>EXTENSIVO</c> e <c>ALTERNANCIA_PEDAGOGICA</c> aceitam ambos.
    /// </summary>
    public RegimeDeFuncionamento RegimeDeFuncionamento { get; private set; }

    /// <summary>Regime de turno declarado — obrigatório, define quantos turnos a oferta ocupa.</summary>
    public RegimeDeTurno RegimeDeTurno { get; private set; }

    /// <summary>
    /// Turnos ocupados pela oferta, em ordem canônica (matutino, vespertino,
    /// noturno). Um turno sob <see cref="Enums.RegimeDeTurno.Regular"/>; dois
    /// distintos sob <see cref="Enums.RegimeDeTurno.Integral"/>.
    /// </summary>
    public IReadOnlyList<TurnoOferta> Turnos => _turnos.AsReadOnly();

    /// <summary>Código e-MEC da oferta por campus-sede (opcional).</summary>
    public string? CodigoEmec { get; private set; }

    /// <summary>Código opcional no sistema acadêmico; o nome não depende do fornecedor do sistema acadêmico.</summary>
    public string? CodigoNoSistemaAcademico { get; private set; }

    /// <summary>Teto de vagas anuais autorizadas no e-MEC (≥ 0) — não são vagas de certame.</summary>
    public int? VagasAnuaisAutorizadas { get; private set; }

    public string? IdentificadorDoCursoNoSistemaAcademico { get; private set; }

    /// <summary>Base legal da oferta — obrigatória quando o programa não é Regular (ADR-0066).</summary>
    public string? BaseLegal { get; private set; }

    public string? AtoAutorizacaoMec { get; private set; }

    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    // EF Core materialization
    private OfertaCurso()
    {
    }

    /// <summary>
    /// Cria uma nova Oferta de Curso a partir da <paramref name="declaracao"/> da gestão. Os enums chegam como tokens
    /// textuais (UPPER_SNAKE): o programa é obrigatório; o formato pedagógico vale PRESENCIAL quando ausente; o regime de
    /// funcionamento, o regime de turno e os turnos são obrigatórios e conferidos entre si. A
    /// <paramref name="unidadeOfertante"/> já chega congelada (resolvida pelo handler via <c>IUnidadeReader</c>). A existência
    /// viva do curso e do local de oferta e a unicidade do código são responsabilidade do handler.
    /// </summary>
    public static Result<OfertaCurso> Criar(
        Guid cursoId,
        Guid localOfertaId,
        UnidadeOfertante unidadeOfertante,
        DeclaracaoDaOfertaDeCurso declaracao)
    {
        ArgumentNullException.ThrowIfNull(unidadeOfertante);

        Result<CamposDaOfertaDeCurso> campos = Conferir(declaracao);
        if (campos.IsFailure)
        {
            return Result<OfertaCurso>.ValidationFailure(campos.Errors);
        }

        var oferta = new OfertaCurso { CursoId = cursoId, LocalOfertaId = localOfertaId, UnidadeOfertante = unidadeOfertante };
        oferta.AplicarCampos(campos.Value!);

        return Result<OfertaCurso>.Success(oferta);
    }

    /// <summary>
    /// Atualiza os atributos editáveis da oferta: o código, o programa, o formato pedagógico, os regimes, os turnos, os códigos
    /// (e-MEC / SGA), o teto de vagas, a base legal e o ato de autorização. <c>CursoId</c>, <c>LocalOfertaId</c> e
    /// <c>UnidadeOfertante</c> são <b>imutáveis</b> — mudar curso×local×unidade caracteriza outra oferta, não uma edição.
    /// Revalida o guard condicional da base legal na transição (Regular→Parfor sem base legal é rejeitado).
    /// </summary>
    public Result Atualizar(DeclaracaoDaOfertaDeCurso declaracao)
    {
        Result<CamposDaOfertaDeCurso> campos = Conferir(declaracao);
        FieldError[] erros = [.. campos.Errors, .. ConferirLimiteDasTurmas(declaracao.VagasAnuaisAutorizadas)];
        if (erros.Length > 0)
        {
            return Result.ValidationFailure(erros);
        }

        AplicarCampos(campos.Value!);

        return Result.Success();
    }

    /// <summary>
    /// Confere a declaração sem construir nem mutar nada, para os handlers falharem rápido antes de qualquer busca no banco
    /// ou em módulo cruzado (validação sempre vence I/O). <see cref="Criar"/> e <see cref="Atualizar"/> revalidam por conta
    /// própria: este método só antecipa a mesma checagem.
    /// </summary>
    public static Result ValidarDeclaracao(DeclaracaoDaOfertaDeCurso declaracao)
    {
        Result<CamposDaOfertaDeCurso> campos = Conferir(declaracao);

        return campos.IsFailure ? Result.ValidationFailure(campos.Errors) : Result.Success();
    }

    private static Result<CamposDaOfertaDeCurso> Conferir(DeclaracaoDaOfertaDeCurso declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);

        return new ValidacaoDaOfertaDeCurso(declaracao).Resolver();
    }

    public static Result ValidarTurma(DeclaracaoDaTurmaDeIngresso declaracao)
    {
        var campos = new ValidacaoDaTurmaDeIngresso(declaracao);
        return campos.Erros.Count == 0 ? Result.Success() : Result.ValidationFailure(campos.Erros);
    }

    public Result<Guid> IncluirTurma(DeclaracaoDaTurmaDeIngresso declaracao)
    {
        var campos = new ValidacaoDaTurmaDeIngresso(declaracao);
        FieldError[] erros = ConferirTurma(campos, null);
        if (erros.Length > 0)
            return Result<Guid>.ValidationFailure(erros);
        TurmaDeIngresso turma = TurmaDeIngresso.Criar(Id, campos);
        _turmasDeIngresso.Add(turma);
        return Result<Guid>.Success(turma.Id);
    }

    public Result AlterarTurma(Guid turmaId, DeclaracaoDaTurmaDeIngresso declaracao)
    {
        var campos = new ValidacaoDaTurmaDeIngresso(declaracao);
        TurmaDeIngresso? turma = _turmasDeIngresso.Find(t => t.Id == turmaId);
        List<FieldError> erros = [.. ConferirTurma(campos, turmaId)];
        if (turma is null)
            erros.Add(new(null, new DomainError(TurmaDeIngressoErrorCodes.NaoEncontrada, "Turma de ingresso não encontrada.")));
        if (erros.Count > 0)
            return Result.ValidationFailure(erros);
        turma!.Aplicar(campos);
        return Result.Success();
    }

    public Result ExcluirTurma(Guid turmaId)
    {
        TurmaDeIngresso? turma = _turmasDeIngresso.Find(t => t.Id == turmaId);
        if (turma is null)
            return Result.Failure(new DomainError(TurmaDeIngressoErrorCodes.NaoEncontrada, "Turma de ingresso não encontrada."));
        _turmasDeIngresso.Remove(turma);
        return Result.Success();
    }

    public IReadOnlyList<FieldError> ConferirLimiteDasTurmas(int? limite)
    {
        if (limite is >= 0 && new TurmasDeIngressoDaOferta(_turmasDeIngresso, limite).ExcedeLimite(limite.Value))
            return [new("vagasAnuaisAutorizadas", new DomainError(OfertaCursoErrorCodes.VagasAnuaisAbaixoDasTurmas, "As vagas anuais não podem ser inferiores à soma das turmas de um ano."))];
        return [];
    }

    private FieldError[] ConferirTurma(ValidacaoDaTurmaDeIngresso campos, Guid? excluirId) =>
        [.. campos.Erros, .. new TurmasDeIngressoDaOferta(_turmasDeIngresso, VagasAnuaisAutorizadas).Conferir(campos, excluirId)];

    private void AplicarCampos(CamposDaOfertaDeCurso campos)
    {
        Codigo = campos.Codigo;
        ProgramaDeOferta = campos.ProgramaDeOferta;
        FormatoPedagogico = campos.FormatoPedagogico;
        RegimeDeFuncionamento = campos.RegimeDeFuncionamento;
        RegimeDeTurno = campos.RegimeDeTurno;
        _turnos = [.. campos.Turnos];
        CodigoEmec = campos.CodigoEmec;
        CodigoNoSistemaAcademico = campos.CodigoNoSistemaAcademico;
        VagasAnuaisAutorizadas = campos.VagasAnuaisAutorizadas;
        IdentificadorDoCursoNoSistemaAcademico = campos.IdentificadorDoCursoNoSistemaAcademico;
        BaseLegal = campos.BaseLegal;
        AtoAutorizacaoMec = campos.AtoAutorizacaoMec;
    }
}
