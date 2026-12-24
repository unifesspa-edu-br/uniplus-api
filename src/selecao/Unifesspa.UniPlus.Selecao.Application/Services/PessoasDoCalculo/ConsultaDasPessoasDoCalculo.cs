namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lista as pessoas de um curso num cálculo da classificação registrado, ou detalha uma delas, com o que quem consulta pode ver. Registra o
/// acesso a cada pessoa da resposta antes de decifrar os nomes: se o registro falha, nada é respondido.
/// </summary>
public sealed class ConsultaDasPessoasDoCalculo(ProjetorDasPessoasDoCalculo projetor, LeituraDoCursoNoCalculo cursos,
    ILeitorDasPessoasDoCurso pessoas, IInscricaoRepository inscricoes, IPaginadorEmMemoria paginador)
{
    internal async Task<Result<PaginaDasPessoasDoCalculo>> ListarAsync(ListarPessoasDoCalculoQuery query, CancellationToken cancellationToken)
    {
        Result autorizada = await projetor.AutorizarAsync(query.ProcessoSeletivoId, query.Item.Fase, query.Filtro, cancellationToken).ConfigureAwait(false);
        if (autorizada.IsFailure) return Result<PaginaDasPessoasDoCalculo>.Failure(autorizada.Error!);
        Result<CursoNoCalculoLido> lido = await cursos.LerAsync(query.ProcessoSeletivoId, query.Item, query.Curso, null, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<PaginaDasPessoasDoCalculo>.Failure(lido.Error!);
        PaginaEmMemoria<PessoaDoCurso> pagina = paginador.PaginarNaOrdem(ListaDasPessoasDoCurso.EmOrdem(lido.Value!.Pessoas, query.Filtro),
            pessoa => ListaDasPessoasDoCurso.Aparece(pessoa, query.Filtro, lido.Value.CalculoConcluido), query.Pagina, Forma(query));
        Result<DecisoesDaProjecao> decisoes = await projetor.DecidirDaListaAsync(
            query.ProcessoSeletivoId, query.Item.Fase, query.Filtro, cancellationToken).ConfigureAwait(false);
        if (decisoes.IsFailure) return Result<PaginaDasPessoasDoCalculo>.Failure(decisoes.Error!);
        IReadOnlyList<PessoaDoCalculoDto> itens = await MontarAsync(lido.Value, pagina.Itens, decisoes.Value!,
            ids => projetor.RegistrarCadaPessoaAsync(decisoes.Value!, ids, cancellationToken),
            static (montagem, pessoa, participacao) => montagem.Montar(pessoa, participacao), cancellationToken).ConfigureAwait(false);
        return Result<PaginaDasPessoasDoCalculo>.Success(new(itens, pagina.Anterior, pagina.Proximo, pagina.Total));
    }

    internal async Task<Result<DetalheDaPessoaDoCalculoDto>> ObterAsync(ObterPessoaDoCalculoQuery query, CancellationToken cancellationToken)
    {
        Result autorizada = await projetor.AutorizarAsync(
            query.ProcessoSeletivoId, query.Item.Fase, FiltroDasPessoasDoCalculo.Nenhum, cancellationToken).ConfigureAwait(false);
        if (autorizada.IsFailure) return Result<DetalheDaPessoaDoCalculoDto>.Failure(autorizada.Error!);
        Result<CursoNoCalculoLido> lido = await cursos.LerAsync(query.ProcessoSeletivoId, query.Item, query.Curso, query.InscricaoId, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<DetalheDaPessoaDoCalculoDto>.Failure(lido.Error!);
        // A mesma recusa para a inscrição que não existe e para a que está em outro curso: a resposta não diz qual das duas é.
        if (lido.Value!.Pessoas.FirstOrDefault(pessoa => pessoa.InscricaoId == query.InscricaoId) is not { } pedida)
            return Result<DetalheDaPessoaDoCalculoDto>.Failure(new(CalculoDaClassificacaoErrorCodes.PessoaNaoEncontradaNoCurso, "A pessoa não foi encontrada neste curso do cálculo."));
        Result<DecisoesDaProjecao> decisoes = await projetor.DecidirDaPessoaAsync(
            query.ProcessoSeletivoId, query.Item.Fase, pedida.InscricaoId, cancellationToken).ConfigureAwait(false);
        if (decisoes.IsFailure) return Result<DetalheDaPessoaDoCalculoDto>.Failure(decisoes.Error!);
        IReadOnlyList<DetalheDaPessoaDoCalculoDto> itens = await MontarAsync(lido.Value, [pedida], decisoes.Value!, _ => projetor.RegistrarCadaClasseAsync(decisoes.Value!, cancellationToken),
            static (montagem, pessoa, participacao) => montagem.Detalhar(pessoa, participacao), cancellationToken).ConfigureAwait(false);
        return Result<DetalheDaPessoaDoCalculoDto>.Success(itens[0]);
    }

    private static string?[] Forma(ListarPessoasDoCalculoQuery query) =>
    [
        query.Curso.CalculoId.ToString("D"), query.Curso.OfertaCursoOrigemId.ToString("D"),
        query.Filtro.Situacao?.Codigo(), query.Filtro.Modalidade, query.Filtro.Remanejadas ? "remanejadas" : null,
    ];

    private async Task<IReadOnlyList<TPessoa>> MontarAsync<TPessoa>(CursoNoCalculoLido curso, IReadOnlyList<PessoaDoCurso> pagina, DecisoesDaProjecao decisoes,
        Func<Guid[], Task> registrar, Func<MontagemDasPessoasDoCalculo, PessoaDoCurso, ParticipacaoNoCalculo, TPessoa> montar, CancellationToken cancellationToken)
    {
        if (pagina.Count == 0) return [];
        Guid processoId = curso.Calculo.ProcessoSeletivoId;
        Guid[] ids = [.. pagina.Select(static pessoa => pessoa.InscricaoId)];
        IReadOnlyList<ParticipacaoNoCalculo> participacoes = await pessoas.LerNoCursoAsync(
            processoId, curso.Calculo.Id, curso.OfertaCursoOrigemId, ids, cancellationToken).ConfigureAwait(false);
        await registrar(ids).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string?> nomes = await NomesAsync(processoId, ids, decisoes, cancellationToken).ConfigureAwait(false);
        MontagemDasPessoasDoCalculo montagem = new(curso, decisoes, nomes);
        Dictionary<Guid, ParticipacaoNoCalculo> porInscricao = participacoes.ToDictionary(static participacao => participacao.InscricaoId);
        return [.. pagina.Select(pessoa => montar(montagem, pessoa, porInscricao[pessoa.InscricaoId]))];
    }

    // O nome é gravado cifrado: sem a permissão, nem é lido.
    private async Task<IReadOnlyDictionary<Guid, string?>> NomesAsync(
        Guid processoId, Guid[] ids, DecisoesDaProjecao decisoes, CancellationToken cancellationToken) =>
        decisoes.PermitePropriedade<PessoaNoCalculoDto>(nameof(PessoaNoCalculoDto.Nome))
            ? (await inscricoes.ObterResumosAsync(processoId, ids, new(Nome: true, Cpf: false), cancellationToken).ConfigureAwait(false))
                .ToDictionary(static resumo => resumo.Id, static resumo => resumo.Nome)
            : new Dictionary<Guid, string?>();
}
