namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A pessoa que atua no julgamento, com a banca e o que a deixa começar a julgar, como estão naquele instante.</summary>
/// <param name="NaVotacao">Quem propõe, vota, encerra a votação, devolve a proposta ou decide, com os lugares da banca, a regra que rege o julgamento e o instante do ato.</param>
/// <param name="Inicio">O fim do prazo de recurso e o que falta reexaminar; só com os dois vencidos a banca julga.</param>
public sealed record AtuacaoNoJulgamento(AtuacaoNaVotacao NaVotacao, InicioDoJulgamento Inicio)
{
    /// <summary>Se a regra que rege o julgamento entrega a decisão a uma só pessoa, sem voto nem votação.</summary>
    public bool UmaSoPessoaDecide => NaVotacao.Regra.AtoIndividualSemVotacao;

    /// <summary>
    /// A designação da pessoa em exercício na banca, ou nula quando ela não está em exercício; só se lê onde uma só pessoa decide.
    /// </summary>
    public Guid? DesignacaoDeQuemAtuaId { get; init; }

    /// <summary>Como o edital entrega os recursos da banca a quem julga; sem declaração, ninguém assume.</summary>
    public DistribuicaoDosCadastrosDaBanca Distribuicao { get; init; } = DistribuicaoDosCadastrosDaBanca.NaoDeclarada;

    public ReservaDoRecurso? Reserva { get; init; }
    public CriterioDeAtribuicaoDoRecurso? Criterio { get; init; }
    public QuemAvaliou QuemAvaliou { get; init; } = QuemAvaliou.Desconhecido;
    public bool? PresidenciaPodeRedesignarRecurso { get; init; }

    internal IEnumerable<FieldError> RecusasDoInicio() => Inicio.Recusas(NaVotacao.Instante);
}
