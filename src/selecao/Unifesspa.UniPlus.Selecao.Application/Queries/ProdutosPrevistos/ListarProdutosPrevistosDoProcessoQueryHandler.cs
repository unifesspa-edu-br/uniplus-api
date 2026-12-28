namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lista os itens que a versão vigente do edital declara publicar, e diz de cada um se está aberto ou publicado.
/// </summary>
/// <remarks>
/// As declarações vêm da versão congelada; a situação vem do registro do ato do processo, que
/// reconhece o item pela identidade estável dele, e não pelo <c>Id</c> do produto na versão. A configuração em rascunho não entra: uma
/// retificação em curso só passa a valer quando publicada. O acesso se decide antes de qualquer leitura da configuração, dos
/// atos e dos documentos.
/// </remarks>
public sealed class ListarProdutosPrevistosDoProcessoQueryHandler(
    ConfiguracaoVigenteDoProcesso configuracoes,
    LeituraDosCiclosDosItens leituraDosCiclos,
    LeituraDoQueOsAtosMostram leituraDosAtos,
    IPublicacoesDoCalculoRepository publicacoesDoCalculo,
    ITipoAtoPublicadoReader tiposDeAto,
    RecursoContraOsItensPrevistos recursos,
    LeituraDoInstanteDoComando instantes)
{
    public async Task<Result<ProdutosPrevistosDoProcessoDto>> Handle(
        ListarProdutosPrevistosDoProcessoQuery query, AcessoALeituraDasPublicacoes acesso, IProcessoSeletivoRepository processos,
        CalculoDoPrazoDeRecurso calculo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(processos);

        Result<AlcanceDasPublicacoes> alcance = await acesso.DosItensPrevistosAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return alcance.IsFailure
            ? Result<ProdutosPrevistosDoProcessoDto>.Failure(alcance.Error!)
            : await ListarAsync(query.ProcessoSeletivoId, alcance.Value!, processos, calculo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ProdutosPrevistosDoProcessoDto>> ListarAsync(
        Guid processoSeletivoId, AlcanceDasPublicacoes alcance, IProcessoSeletivoRepository processos, CalculoDoPrazoDeRecurso calculo, CancellationToken cancellationToken)
    {
        Result<InstanteDoComando> instante = instantes.Ler();
        if (instante.IsFailure)
        {
            return Result<ProdutosPrevistosDoProcessoDto>.Failure(instante.Error!);
        }

        return await processos.ObterNomeAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false) is { } nome
            ? await LerEProjetarAsync((processoSeletivoId, nome), instante.Value, alcance, calculo, cancellationToken).ConfigureAwait(false)
            : Result<ProdutosPrevistosDoProcessoDto>.Failure(AcessoAoProcesso.NaoEncontrado());
    }

    private async Task<Result<ProdutosPrevistosDoProcessoDto>> LerEProjetarAsync(
        (Guid Id, string Nome) processo, InstanteDoComando instante, AlcanceDasPublicacoes alcance, CalculoDoPrazoDeRecurso calculo, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(processo.Id, instante.Instante, cancellationToken).ConfigureAwait(false);
        return vigente.IsFailure
            ? Result<ProdutosPrevistosDoProcessoDto>.Failure(vigente.Error!)
            : await ProjetarAsync(processo, vigente.Value!, instante, alcance, calculo, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ProdutosPrevistosDoProcessoDto>> ProjetarAsync(
        (Guid Id, string Nome) processo, ConfiguracaoVigente vigente, InstanteDoComando instante, AlcanceDasPublicacoes alcance, CalculoDoPrazoDeRecurso calculo, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> ciclos = await leituraDosCiclos.LerAsync(processo.Id, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (ciclos.IsFailure)
        {
            return Result<ProdutosPrevistosDoProcessoDto>.Failure(ciclos.Error!);
        }

        Result<RecursosContraOsPreliminares> doRecurso = await recursos
            .LerAsync(processo.Id, instante.Instante, vigente.Configuracao, ciclos.Value!, cancellationToken).ConfigureAwait(false);
        if (doRecurso.IsFailure) return Result<ProdutosPrevistosDoProcessoDto>.Failure(doRecurso.Error!);
        LeituraDosProdutosPrevistos leitura = await LerOQueSeProjetaAsync(
            processo, vigente, ciclos.Value!, doRecurso.Value!, instante.Dia, alcance, cancellationToken).ConfigureAwait(false);
        return Projetar(leitura, alcance, calculo, instante.Instante);
    }

    private static Result<ProdutosPrevistosDoProcessoDto> Projetar(
        LeituraDosProdutosPrevistos leitura, AlcanceDasPublicacoes alcance, CalculoDoPrazoDeRecurso calculo, DateTimeOffset instante)
    {
        Result<IReadOnlyDictionary<Guid, PrazoPrevistoDoRecursoDto>> prazos = PrazosPrevistosDosProdutos.Calcular(leitura, alcance, calculo, instante);
        return prazos.IsFailure
            ? Result<ProdutosPrevistosDoProcessoDto>.Failure(prazos.Error!)
            : Result<ProdutosPrevistosDoProcessoDto>.Success(ProjecaoDosProdutosPrevistos.Projetar(
                leitura with { PrazosPrevistos = prazos.Value! }, alcance));
    }

    private async Task<LeituraDosProdutosPrevistos> LerOQueSeProjetaAsync(
        (Guid Id, string Nome) processo, ConfiguracaoVigente vigente, CiclosDosItensDoEdital ciclos,
        RecursosContraOsPreliminares doRecurso, DateOnly hoje, AlcanceDasPublicacoes alcance, CancellationToken cancellationToken)
    {
        IEnumerable<AtoDoProcesso> atosDosItens = ciclos.Cadeias.AtosDe(ProjecaoDosProdutosPrevistos.ItensAlcancados(vigente.Configuracao, alcance));
        Func<AtoDoProcesso, AtoDoProcessoDto> projetarAto = await leituraDosAtos.LerAsync(processo.Id, atosDosItens, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<string> tipos = await LerTiposVigentesAsync(vigente, hoje, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> comCalculo = await LerAtosComCalculoAsync(vigente.Configuracao, ciclos, alcance, cancellationToken).ConfigureAwait(false);
        return new(
            processo.Nome, vigente, ciclos, tipos, projetarAto, doRecurso, comCalculo,
            itemId => recursos.AvisoAntesDePublicar(vigente.Configuracao, itemId));
    }

    // O ato e a ligação dele ao cálculo são gravados juntos: lidas depois dos atos, as ligações incluem a de todo ato já lido.
    private async Task<IReadOnlySet<Guid>> LerAtosComCalculoAsync(
        ConfiguracaoPublicada configuracao, CiclosDosItensDoEdital ciclos, AlcanceDasPublicacoes alcance, CancellationToken cancellationToken)
    {
        Guid[] vigentes = [.. ProjecaoDosProdutosPrevistos.DeclaradosAlcancados(configuracao, alcance)
            .Where(static item => item.DecideClassificacao)
            .Select(item => ciclos.AtoVigenteDe(OcorrenciaDaPublicacao.DoItem(item.Item.Chave)))
            .OfType<AtoDoProcesso>().Select(static ato => ato.Id).Distinct()];
        return vigentes.Length == 0
            ? FrozenSet<Guid>.Empty
            : await publicacoesDoCalculo.ListarAtosComCalculoAsync(vigentes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlySet<string>> LerTiposVigentesAsync(ConfiguracaoVigente vigente, DateOnly hoje, CancellationToken cancellationToken)
    {
        IReadOnlyList<TipoAtoPublicadoView> tipos = await tiposDeAto.ListarVigentesAsync(
            ProjecaoDosProdutosPrevistos.TiposDeAtoDeclarados(vigente.Configuracao),
            hoje, cancellationToken).ConfigureAwait(false);
        return tipos.Select(static t => t.Codigo).ToHashSet(StringComparer.Ordinal);
    }
}
