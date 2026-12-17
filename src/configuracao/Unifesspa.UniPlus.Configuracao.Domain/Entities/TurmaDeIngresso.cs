namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Turma de ingresso de uma <see cref="OfertaCurso"/>: diz quantas vagas há em cada entrada, em que ano e período do
/// calendário do sistema acadêmico, e com que currículo. A turma existe só no Uni+ (o sistema acadêmico não tem turma) e é
/// criada, alterada e excluída pela oferta, que confere as regras que olham as outras turmas (ADR-0066, Emenda 2).
/// </summary>
/// <remarks>A exclusão é física: a turma não tem exclusão lógica, e o número e o nome voltam a ficar livres.</remarks>
public sealed class TurmaDeIngresso : EntityBase, IAuditableEntity
{
    public Guid OfertaCursoId { get; private set; }

    /// <summary>Número da turma, de 1 a 99, único na oferta e no ano de ingresso; a numeração recomeça a cada ano.</summary>
    public int Numero { get; private set; }

    /// <summary>Nome da turma, sem espaços nas pontas; único na oferta, no ano e no período de ingresso.</summary>
    public string Nome { get; private set; } = string.Empty;

    public int AnoDeIngresso { get; private set; }

    /// <summary>Período do calendário de 4 períodos do sistema acadêmico; 2 e 4 são os semestres regulares.</summary>
    public int PeriodoDeIngresso { get; private set; }

    public int TotalDeVagas { get; private set; }

    /// <summary>Currículo informado pela gestão, guardado sem interpretação: nunca deduzido e não conferido no cadastro.</summary>
    public string IdentificadorDoCurriculoNoSistemaAcademico { get; private set; } = string.Empty;

    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    /// <summary>O nome na forma de comparação (sem acento e em minúsculas); o banco guarda a mesma forma em coluna gerada.</summary>
    internal string NomeNaFormaDeComparacao => FormaParaComparacao.De(Nome);

    // EF Core materialization
    private TurmaDeIngresso()
    {
    }

    /// <summary>
    /// Confere só os seis campos da declaração, sem olhar a oferta: serve aos pedidos que a oferta inexistente recusa depois
    /// de acumular as recusas de campo.
    /// </summary>
    public static Result ValidarDeclaracao(DeclaracaoDaTurmaDeIngresso declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        IReadOnlyList<FieldError> recusas = new ValidacaoDaTurmaDeIngresso(declaracao).Resolver().Recusas;

        return recusas.Count == 0 ? Result.Success() : Result.ValidationFailure(recusas);
    }

    internal static TurmaDeIngresso Criar(Guid ofertaCursoId, CamposDaTurmaDeIngresso campos)
    {
        TurmaDeIngresso turma = new() { OfertaCursoId = ofertaCursoId };
        turma.Aplicar(campos);

        return turma;
    }

    internal void Aplicar(CamposDaTurmaDeIngresso campos)
    {
        Numero = campos.Numero;
        Nome = campos.Nome;
        AnoDeIngresso = campos.AnoDeIngresso;
        PeriodoDeIngresso = campos.PeriodoDeIngresso;
        TotalDeVagas = campos.TotalDeVagas;
        IdentificadorDoCurriculoNoSistemaAcademico = campos.IdentificadorDoCurriculoNoSistemaAcademico;
    }
}
