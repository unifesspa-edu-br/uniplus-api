namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lista as pessoas de um curso num cálculo da classificação registrado, com o que quem consulta pode ver. Registra o acesso a cada pessoa
/// da página antes de decifrar os nomes: se o registro falha, nada é respondido.
/// </summary>
public sealed class ConsultaDasPessoasDoCalculo(ProjetorDasPessoasDoCalculo projetor, LeituraDoCursoNoCalculo cursos,
    ILeitorDasPessoasDoCurso pessoas, IInscricaoRepository inscricoes, IPaginadorEmMemoria paginador)
{
    internal async Task<Result<PaginaDasPessoasDoCalculo>> ListarAsync(ListarPessoasDoCalculoQuery query, CancellationToken cancellationToken)
    {
        Result<DecisoesDaProjecao> decisoes = await projetor.AutorizarAsync(query.ProcessoSeletivoId, query.Item.Fase, query.Filtro, cancellationToken).ConfigureAwait(false);
        if (decisoes.IsFailure) return Result<PaginaDasPessoasDoCalculo>.Failure(decisoes.Error!);
        Result<CursoNoCalculoLido> lido = await cursos.LerAsync(query.ProcessoSeletivoId, query.Item, query.Curso, null, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<PaginaDasPessoasDoCalculo>.Failure(lido.Error!);
        PaginaEmMemoria<PessoaDoCurso> pagina = paginador.PaginarNaOrdem(ListaDasPessoasDoCurso.EmOrdem(lido.Value!.Pessoas, query.Filtro),
            pessoa => ListaDasPessoasDoCurso.Aparece(pessoa, query.Filtro, lido.Value.CalculoConcluido), query.Pagina, Forma(query));
        IReadOnlyList<PessoaDoCalculoDto> itens = await MontarAsync(lido.Value, pagina.Itens, decisoes.Value!, cancellationToken).ConfigureAwait(false);
        return Result<PaginaDasPessoasDoCalculo>.Success(new(itens, pagina.Anterior, pagina.Proximo, pagina.Total));
    }

    private static string?[] Forma(ListarPessoasDoCalculoQuery query) =>
    [
        query.Curso.CalculoId.ToString("D"), query.Curso.OfertaCursoOrigemId.ToString("D"),
        query.Filtro.Situacao?.Codigo(), query.Filtro.Modalidade, query.Filtro.Remanejadas ? "remanejadas" : null,
    ];

    private async Task<IReadOnlyList<PessoaDoCalculoDto>> MontarAsync(
        CursoNoCalculoLido curso, IReadOnlyList<PessoaDoCurso> pagina, DecisoesDaProjecao decisoes, CancellationToken cancellationToken)
    {
        if (pagina.Count == 0) return [];
        Guid processoId = curso.Calculo.ProcessoSeletivoId;
        Guid[] ids = [.. pagina.Select(static pessoa => pessoa.InscricaoId)];
        IReadOnlyList<ParticipacaoNoCalculo> participacoes = await pessoas.LerNoCursoAsync(
            processoId, curso.Calculo.Id, curso.OfertaCursoOrigemId, ids, cancellationToken).ConfigureAwait(false);
        await projetor.RegistrarAsync(decisoes, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string?> nomes = await NomesAsync(processoId, ids, decisoes, cancellationToken).ConfigureAwait(false);
        MontagemDasPessoasDoCalculo montagem = new(curso, decisoes, nomes);
        Dictionary<Guid, ParticipacaoNoCalculo> porInscricao = participacoes.ToDictionary(static participacao => participacao.InscricaoId);
        return [.. pagina.Select(pessoa => montagem.Montar(pessoa, porInscricao[pessoa.InscricaoId]))];
    }

    // O nome é gravado cifrado: sem a permissão, nem é lido.
    private async Task<IReadOnlyDictionary<Guid, string?>> NomesAsync(
        Guid processoId, Guid[] ids, DecisoesDaProjecao decisoes, CancellationToken cancellationToken) =>
        decisoes.PermitePropriedade<PessoaDoCalculoDto>(nameof(PessoaDoCalculoDto.Nome))
            ? (await inscricoes.ObterResumosAsync(processoId, ids, new(Nome: true, Cpf: false), cancellationToken).ConfigureAwait(false))
                .ToDictionary(static resumo => resumo.Id, static resumo => resumo.Nome)
            : new Dictionary<Guid, string?>();
}
