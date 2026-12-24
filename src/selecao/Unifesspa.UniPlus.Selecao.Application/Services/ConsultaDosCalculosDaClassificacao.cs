namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lista os cálculos registrados de um item do edital e detalha um deles, só com quantidades. Lê tudo no mesmo instante.</summary>
public sealed class ConsultaDosCalculosDaClassificacao(ConfiguracaoVigenteDoProcesso configuracoes, LeituraDaOcorrenciaDoItem ocorrencias,
    ILeitorDoUltimoCalculoDaClassificacao ultimos, ILeitorDosCalculosDaClassificacao calculos, ILeituraNoMesmoInstante leitura,
    ProjetorDasPessoasDoCalculo projetor)
{
    internal Task<Result<PaginaDeCalculosDaClassificacao>> ListarAsync(ListarCalculosDaClassificacaoQuery query, CancellationToken cancellationToken) =>
        leitura.LerAsync(async cancelamento =>
        {
            Result<ItemComVigente> lido = await ItemAsync(query.ProcessoSeletivoId, query.Item, cancelamento).ConfigureAwait(false);
            if (lido.IsFailure) return Result<PaginaDeCalculosDaClassificacao>.Failure(lido.Error!);
            (string item, Guid? vigente) = lido.Value!;
            PaginaDeCalculosRegistrados pagina = await calculos.ListarAsync(query.ProcessoSeletivoId, item, query.Pagina, cancelamento).ConfigureAwait(false);
            int? total = query.IncluirTotal ? await calculos.ContarAsync(query.ProcessoSeletivoId, item, cancelamento).ConfigureAwait(false) : null;
            return Result<PaginaDeCalculosDaClassificacao>.Success(
                new([.. pagina.Itens.Select(calculo => NaLista(calculo, vigente))], pagina.Anterior, pagina.Proximo, total));
        }, cancellationToken);

    internal async Task<Result<DetalheDoCalculoDaClassificacaoDto>> DetalharAsync(ObterCalculoDaClassificacaoQuery query, CancellationToken cancellationToken)
    {
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(query.ProcessoSeletivoId, query.Item.Fase, cancellationToken).ConfigureAwait(false);
        return await leitura.LerAsync(cancelamento => DetalharNoInstanteAsync(query, decisoes, cancelamento), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DetalheDoCalculoDaClassificacaoDto>> DetalharNoInstanteAsync(
        ObterCalculoDaClassificacaoQuery query, DecisoesDaProjecao decisoes, CancellationToken cancellationToken)
    {
        Result<ItemComVigente> lido = await ItemAsync(query.ProcessoSeletivoId, query.Item, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Result<DetalheDoCalculoDaClassificacaoDto>.Failure(lido.Error!);
        QuantidadesDoCalculo? calculo = await calculos.ObterAsync(query.ProcessoSeletivoId, lido.Value!.Item, query.CalculoId, cancellationToken).ConfigureAwait(false);
        if (calculo is null) return Result<DetalheDoCalculoDaClassificacaoDto>.Failure(NaoEncontrado());
        // Os nomes são os do edital que o cálculo leu, e não os do atual.
        Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(
            query.ProcessoSeletivoId, calculo.Calculo.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        return lida.IsSuccess
            ? Result<DetalheDoCalculoDaClassificacaoDto>.Success(Detalhe(calculo, lido.Value.Vigente, lida.Value!.Configuracao.Vagas, decisoes))
            : Result<DetalheDoCalculoDaClassificacaoDto>.Failure(lida.Error!);
    }

    private async Task<Result<ItemComVigente>> ItemAsync(Guid processoSeletivoId, ItemDaClassificacao item, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(processoSeletivoId, item.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<ItemComVigente>.Failure(lida.Error!);
        Result<OcorrenciaDoItemDoEdital> ocorrencia = await ocorrencias.LerAsync(processoSeletivoId, item.ProdutoId, lida.Value!, cancellationToken).ConfigureAwait(false);
        if (ocorrencia.IsFailure) return Result<ItemComVigente>.Failure(ocorrencia.Error!);
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(ocorrencia.Value!, cancellationToken).ConfigureAwait(false);
        return Result<ItemComVigente>.Success(new(ocorrencia.Value!.ItemDoEdital, ultimo?.Id));
    }

    internal static DomainError NaoEncontrado() =>
        new(CalculoDaClassificacaoErrorCodes.CalculoNaoEncontrado, "O cálculo não existe ou é de outro item do edital.");

    private static CalculoDaClassificacaoDoItemDto NaLista(CalculoDaClassificacao calculo, Guid? vigente) => new(calculo.Id, calculo.CicloDoItem,
        calculo.NumeroDoCalculo, CodigoComRotulo<SituacaoDoCalculo>.De(calculo.Situacao), calculo.CalculadoEm, calculo.CalculadoPorNome, calculo.Id == vigente);

    private static DetalheDoCalculoDaClassificacaoDto Detalhe(
        QuantidadesDoCalculo lido, Guid? vigente, VagasDeclaradas vagas, DecisoesDaProjecao decisoes)
    {
        CalculoDaClassificacao calculo = lido.Calculo;
        IReadOnlyDictionary<Guid, string> nomes = NomesDosCursosDoProcesso.De(vagas);
        return new(calculo.Id, calculo.CicloDoItem, calculo.NumeroDoCalculo, CodigoComRotulo<SituacaoDoCalculo>.De(calculo.Situacao),
            calculo.CalculadoEm, calculo.CalculadoPorNome, calculo.Id == vigente, lido.Totais,
            [.. vagas.DistribuicaoVagas.Join(lido.Ofertas, static oferta => oferta.OfertaCursoOrigemId, static oferta => oferta.OfertaCursoOrigemId,
                (oferta, quantidades) => Curso(quantidades, nomes[oferta.OfertaCursoOrigemId],
                    NaOrdemDoEdital(oferta, vagas.Preenchimento!, quantidades, calculo.Situacao == SituacaoDoCalculo.Concluido)))],
            decisoes.PermitePropriedade<PessoaNoCalculoDto>(nameof(PessoaNoCalculoDto.Nome)),
            decisoes.PermitePropriedade<PessoaNoCalculoDto>(nameof(PessoaNoCalculoDto.Modalidades)));
    }

    private static CursoNoCalculoDto Curso(QuantidadesDaOferta oferta, string nome, IReadOnlyList<ModalidadeNoCalculoDto> modalidades) => new(
        oferta.OfertaCursoOrigemId, nome, CodigoComRotulo<SituacaoDaOfertaNoCalculo>.De(oferta.Situacao),
        modalidades.Sum(static m => m.Vagas), modalidades.Sum(static m => m.Preenchidas), modalidades.Sum(static m => m.VagasOcupadasPorOutraModalidade),
        modalidades.Sum(static m => m.SemCandidato), modalidades.Sum(static m => m.EmDisputa), modalidades.Sum(static m => m.NaoCalculadas),
        modalidades.Any(static m => m.PessoasNaListaDeEspera is null) ? null : oferta.PessoasNaListaDeEspera, oferta.EmpatesSemCriterio, modalidades);

    private static ModalidadeNoCalculoDto[] NaOrdemDoEdital(
        ConfiguracaoDistribuicaoVagas oferta, PreenchimentoDasVagas preenchimento, QuantidadesDaOferta quantidades, bool temListaDeEspera)
    {
        Dictionary<string, string> nomes = oferta.Modalidades.ToDictionary(static m => m.Codigo, static m => m.Nome, StringComparer.Ordinal);
        return [.. preenchimento.OrdemDeOcupacao.Join(quantidades.Modalidades, static posicao => posicao.ModalidadeCodigo, static m => m.Vagas.Modalidade,
            (_, m) => new ModalidadeNoCalculoDto(m.Vagas.Modalidade, nomes[m.Vagas.Modalidade], m.Vagas.Ofertadas, m.Vagas.Preenchidas,
                m.OcupadasPorOutraModalidade, m.PessoasEmVagaDeOutraModalidade, m.Vagas.SemCandidato, m.Vagas.EmDisputa, m.Vagas.NaoCalculadas,
                temListaDeEspera ? m.PessoasNaListaDeEspera : null), StringComparer.Ordinal)];
    }

    /// <param name="Item">A identidade do item entre versões.</param>
    /// <param name="Vigente">O cálculo mais recente do ciclo atual; nulo quando não há.</param>
    private sealed record ItemComVigente(string Item, Guid? Vigente);
}
