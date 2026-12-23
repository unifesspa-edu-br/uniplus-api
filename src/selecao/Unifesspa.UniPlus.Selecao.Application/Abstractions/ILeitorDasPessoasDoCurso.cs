namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Lê as pessoas de um curso num cálculo da classificação registrado. Não autoriza nem decide a situação de ninguém: quem chama já decidiu
/// a permissão antes de qualquer leitura (ADR-0078).
/// </summary>
public interface ILeitorDasPessoasDoCurso
{
    /// <summary>Todas as pessoas do curso, inclusive as eliminadas, só com o que serve para filtrar e ordenar a lista.</summary>
    /// <param name="inscricaoId">Nula para todas; informada, lê só essa pessoa.</param>
    /// <returns>Sem ordem definida, e vazia no curso que ninguém escolheu ou sem a inscrição informada;
    /// nulo quando o cálculo não é do processo ou não tem o curso.</returns>
    Task<IReadOnlyList<PessoaDoCurso>?> ListarAsync(
        Guid processoId, Guid calculoId, Guid ofertaCursoOrigemId, Guid? inscricaoId = null, CancellationToken cancellationToken = default);

    /// <summary>O que o cálculo do processo concluiu neste curso sobre as inscrições informadas, sem o que concluiu nos outros cursos delas.</summary>
    /// <returns>
    /// Sem ordem definida, com as edições do ENEM e as eliminações; a vaga e as colocações na lista de espera não são lidas. A inscrição que não participa
    /// do curso nesse cálculo fica de fora.
    /// </returns>
    Task<IReadOnlyList<ParticipacaoNoCalculo>> LerNoCursoAsync(
        Guid processoId, Guid calculoId, Guid ofertaCursoOrigemId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}

/// <summary>Uma pessoa na lista de um curso. A modalidade é dado pessoal sensível: a representação em texto não a mostra.</summary>
public sealed record PessoaDoCurso : ILinhaDaInscricao
{
    public required Guid InscricaoId { get; init; }
    public required string? NumeroInscricao { get; init; }

    /// <summary>1 para a 1ª opção de curso, 2 para a 2ª.</summary>
    public required int NumeroDaOpcao { get; init; }

    /// <summary>Nula só para quem foi eliminado.</summary>
    public required int? Posicao { get; init; }

    /// <summary>Os códigos das modalidades em que concorria, em ordem alfabética, e não na do quadro do edital.</summary>
    public required IReadOnlyList<string> Modalidades { get; init; }

    public required bool Eliminada { get; init; }
    public required bool EmDisputaPelaUltimaVaga { get; init; }

    /// <summary>A vaga ocupada neste curso; nula quando não ocupou nenhuma.</summary>
    public required VagaDaPessoaNoCurso? Vaga { get; init; }

    public required bool TemVagaEmOutroCurso { get; init; }

    /// <summary>Uma por modalidade em que espera vaga neste curso; vazia para todos no cálculo que parou por empate.</summary>
    public IReadOnlyList<ColocacaoDaPessoaNaModalidade> Colocacoes { get; init; } = [];

    public override string ToString() => $"{nameof(PessoaDoCurso)} {InscricaoId}";
}

/// <summary>As duas modalidades diferem quando a vaga foi remanejada.</summary>
public sealed record VagaDaPessoaNoCurso(string ModalidadeDaVaga, string ModalidadeUtilizada);

/// <param name="Colocacao">A partir de 1, na lista de espera da modalidade.</param>
public sealed record ColocacaoDaPessoaNaModalidade(string Modalidade, int Colocacao);
