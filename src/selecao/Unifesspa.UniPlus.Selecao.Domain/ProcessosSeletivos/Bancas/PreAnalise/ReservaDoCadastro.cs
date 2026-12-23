namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using System.Collections.Immutable;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A quem um cadastro da banca de análise está reservado: quem concluiu a pré-análise dele e está em exercício nesta banca (UNI-REQ-0644).
/// A reserva não é gravada: designação revogada ou substituição a desfazem, e ela volta quando a pessoa volta ao exercício. Ela impede
/// outra pessoa de assumir o cadastro livre, e não impede a presidência de o atribuir com justificativa (ADR-0158).
/// </summary>
public sealed record ReservaDoCadastro
{
    private readonly ImmutableArray<Guid> _designacoes;

    private ReservaDoCadastro(ImmutableArray<Guid> designacoes) => _designacoes = designacoes;

    /// <summary>As designações em exercício a quem o cadastro está reservado; vazio quando ele está livre.</summary>
    public IReadOnlyList<Guid> Designacoes => _designacoes;

    public bool Existe => !_designacoes.IsEmpty;

    /// <summary>Aplica a regra ao cadastro que ninguém assumiu.</summary>
    /// <param name="quemConcluiu">Quem fez a última conclusão de cada pré-análise da mesma convocação.</param>
    /// <param name="emExercicio">As designações em exercício na banca de análise.</param>
    public static ReservaDoCadastro De(IReadOnlyCollection<PessoaDaBanca> quemConcluiu, IReadOnlyCollection<DesignacaoNaBanca> emExercicio)
    {
        ArgumentNullException.ThrowIfNull(quemConcluiu);
        ArgumentNullException.ThrowIfNull(emExercicio);
        return new([.. emExercicio.Where(designacao => quemConcluiu.Any(pessoa => AMesma(pessoa, designacao.Pessoa)))
            .Select(static designacao => designacao.Id).Order()]);
    }

    public bool ReservadoA(Guid designacaoId) => _designacoes.Contains(designacaoId);

    /// <summary>A recusa de quem quer assumir o cadastro reservado a outra pessoa; não diz a quem.</summary>
    public DomainError? RecusaParaAssumir(Guid designacaoId) =>
        Existe && !ReservadoA(designacaoId) ? AvaliacaoDaConvocacaoErrors.Reservada() : null;

    // O nome vem do provedor de identidade e pode mudar entre uma designação e outra.
    private static bool AMesma(PessoaDaBanca uma, PessoaDaBanca outra) => uma.Emissor == outra.Emissor && uma.ContaId == outra.ContaId;
}
