namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>As pessoas de um curso num cálculo da classificação registrado, em páginas.</summary>
/// <param name="Item">O item em que o acesso foi decidido: a consulta lê a mesma versão publicada.</param>
public sealed record ListarPessoasDoCalculoQuery(Guid ProcessoSeletivoId, ItemDaClassificacao Item, CursoDeUmCalculo Curso,
    FiltroDasPessoasDoCalculo Filtro, PedidoDaPaginaEmMemoria Pagina) : IQuery<Result<PaginaDasPessoasDoCalculo>>;

public sealed record CursoDeUmCalculo(Guid CalculoId, Guid OfertaCursoOrigemId);

/// <param name="Situacao">Nula para todas.</param>
/// <param name="Modalidade">O código da modalidade em que a pessoa concorre, com ou sem vaga; nulo para todas.</param>
/// <param name="Remanejadas">Só quem ocupou vaga de outra modalidade.</param>
public sealed record FiltroDasPessoasDoCalculo(SituacaoNoCurso? Situacao, string? Modalidade, bool Remanejadas)
{
    public static FiltroDasPessoasDoCalculo Nenhum { get; } = new(null, null, false);

    /// <summary>Se o resultado do filtro diz a situação ou a modalidade de alguém. A eliminação aparece em toda resposta.</summary>
    public bool RevelaDadoSensivel => this is not { Situacao: null or SituacaoNoCurso.Eliminada, Modalidade: null, Remanejadas: false };
}

public sealed record PaginaDasPessoasDoCalculo(IReadOnlyList<PessoaDoCalculoDto> Itens,
    (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo, int Total);
