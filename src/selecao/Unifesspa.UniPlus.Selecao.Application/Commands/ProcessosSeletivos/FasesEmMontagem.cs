namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ProcessosSeletivos.Chaves;
using Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Domain.ValueObjects;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

/// <summary>
/// As fases de uma edição do cronograma enquanto são montadas a partir do payload, resolvendo no cadastro atual a
/// tipo de fase, a unidade responsável, as bancas, os produtos, a regra de recurso e o vocabulário de dados do enquadramento
/// da regra de homologação (ADR-0125). Guarda o que a
/// edição acumula, as fases montadas e as recusas, e por isso vive só pela duração dela.
/// </summary>
/// <remarks>
/// Nenhuma passada pura antecede os cadastros: os tipos de decisão são conferidos pelo domínio, na fábrica da fase,
/// junto das demais violações dela. A data de origem é cópia do tipo de fase, o papel de cada produto depende do
/// catálogo de tipos de ato e os candidatos atendidos pela banca dependem do cadastro de categorias, e por isso as
/// recusas de produto e as da fábrica da fase acumulam por fase, e a recusa do domínio sai como lote, com o campo de
/// cada violação. A regra de recurso e a regra de homologação recusadas também acumulam, sem impedir as demais partes
/// nem as demais fases. Os insumos que faltam inteiro interrompem a montagem, levando junto o que já foi
/// acumulado: parar é decidir o que ainda dá para avaliar, não apagar defeito já diagnosticado. A ordem
/// continua só no domínio, coberta pelo FluentValidation, e o período (fim depois do início) acumula na
/// fábrica da fase, para a resposta trazê-la junto das outras violações da mesma fase.
/// </remarks>
internal sealed class FasesEmMontagem
{
    private readonly CadastrosDasFases _cadastros;
    private readonly IReadOnlyCollection<FaseCronograma> _fasesGravadas;
    private MontagemDasBancasDaFase _bancas = null!;
    private readonly ProcessoSeletivo _processo;
    private readonly MontagemDosProdutosDaFase _produtos;
    private readonly MontagemDaRegraDeRecursoDaFase _regraDeRecurso;
    private readonly MontagemDaRegraDeHomologacao _regraDeHomologacao;
    private readonly ChavesEmUso _chaves = new();
    private readonly List<FieldError> _recusas = [];
    private readonly List<FaseCronograma> _fases = [];
    private readonly List<ConferenciaDaBancaDeclarada> _conferenciasDasBancas = [];

    public FasesEmMontagem(ProcessoSeletivo processo, CadastrosDasFases cadastros, AtosConsultadosNaEdicao atos)
    {
        _cadastros = cadastros;
        _processo = processo;
        _fasesGravadas = processo.CronogramaFases;
        _produtos = new MontagemDosProdutosDaFase(atos);
        _regraDeRecurso = new MontagemDaRegraDeRecursoDaFase(
            cadastros.Regras, atos, AncorasJaDeclaradas(processo), processo.Etapas.Any(static e => e.DeclaraNotaDoEnem));
        _regraDeHomologacao = new MontagemDaRegraDeHomologacao(cadastros.Catalogos, processo);
    }

    public async Task<Result<FasesMontadas>> MontarAsync(
        IReadOnlyList<FaseCronogramaInput> fases, CancellationToken cancellationToken)
    {
        await PrepararAsync(fases, cancellationToken).ConfigureAwait(false);
        for (int indice = 0; indice < fases.Count; indice++)
        {
            Result interrupcao = await MontarFaseAsync(fases[indice], indice, cancellationToken).ConfigureAwait(false);
            if (interrupcao.IsFailure)
            {
                return FalhaInterrompida(interrupcao, fases, indice);
            }
        }

        ResolverReferencias(fases);
        return ResultadoDaMontagem();
    }

    // As modalidades da convocação de todas as bancas das fases são lidas numa só consulta, antes de montar a primeira banca.
    private async Task PrepararAsync(IReadOnlyList<FaseCronogramaInput> fases, CancellationToken cancellationToken)
    {
        ReservarChaves(fases);
        await _cadastros.ModalidadesDaConvocacao
            .LerAsync(fases.SelectMany(static fase => fase.BancasRequeridas).Select(static banca => banca.ModalidadesDaConvocacao), cancellationToken)
            .ConfigureAwait(false);
        _bancas = new MontagemDasBancasDaFase(_cadastros, ChavesDasBancasNaEdicao.DasFases(_processo, fases), _processo);
    }

    private Result<FasesMontadas> ResultadoDaMontagem() => _recusas.Count > 0
        ? Result<FasesMontadas>.ValidationFailure(_recusas)
        : Result<FasesMontadas>.Success(new FasesMontadas(_fases, new ConferenciasDasBancasPorChave(_conferenciasDasBancas)));

    private void ResolverReferencias(IReadOnlyList<FaseCronogramaInput> fases)
    {
        for (int indice = 0; indice < fases.Count; indice++)
        {
            ResolverReferencia(fases[indice], fases, indice);
        }
    }

    private void ResolverReferencia(FaseCronogramaInput input, IReadOnlyList<FaseCronogramaInput> fases, int indice)
    {
        if (input.ReferenciaTemporalDosDados is not { } referencia) return;
        bool fora = referencia.TipoFaseId is { } id && !fases.Any(f => f.TipoFaseId == id);
        Guid? faseId = IdDaFaseCitada(referencia.TipoFaseId);
        Result<ReferenciaTemporalDados> criada = ReferenciaTemporalDados.Criar(referencia.Tipo, referencia.Data, faseId);
        _recusas.AddRange(criada.Errors.Select(e => ComIndice(NoCampoDaReferencia(e), indice)));
        if (fora) _recusas.Add(new($"fases[{indice}].referenciaTemporalDosDados.tipoFaseId", new DomainError(
            "ReferenciaTemporalDados.FaseNaoPertenceAoProcesso", "A fase de referência da data deve ser uma das fases do cronograma do processo.")));
        if (criada.IsSuccess && !fora) _fases.FirstOrDefault(f => f.TipoFaseOrigemId == input.TipoFaseId)?.DefinirReferenciaTemporalDosDados(criada.Value);
    }

    private Guid? IdDaFaseCitada(Guid? tipoDeFaseId) => tipoDeFaseId is null ? null
        : _fases.FirstOrDefault(f => f.TipoFaseOrigemId == tipoDeFaseId)?.Id ?? Guid.NewGuid();

    private static FieldError NoCampoDaReferencia(FieldError erro) => erro with
    {
        Field = $"referenciaTemporalDosDados.{(erro.Field == "faseId" ? "tipoFaseId" : erro.Field)}",
    };

    private Result<FasesMontadas> FalhaInterrompida(Result interrupcao, IReadOnlyList<FaseCronogramaInput> fases, int indice) =>
        Result<FasesMontadas>.ValidationFailure([.. _recusas, .. interrupcao.Errors, .. CamposAusentesDasFasesSeguintes(fases, indice)]);

    // A montagem interrompida não examina as fases seguintes, mas a ausência de campo obrigatório nelas independe do que interrompeu.
    private static IEnumerable<FieldError> CamposAusentesDasFasesSeguintes(IReadOnlyList<FaseCronogramaInput> fases, int indiceInterrompido) =>
        Enumerable.Range(indiceInterrompido + 1, fases.Count - indiceInterrompido - 1)
            .SelectMany(indice => RecusasDosCamposAusentes(fases[indice]).Select(recusa => ComIndice(recusa, indice)));

    private void ReservarChaves(IReadOnlyList<FaseCronogramaInput> fases)
    {
        foreach (FaseCronograma fase in _fasesGravadas.Where(fase => fases.Any(declarada => declarada.TipoFaseId == fase.TipoFaseOrigemId)))
        {
            _chaves.Adicionar(fase.Chave);
        }
    }

    // As âncoras que o cronograma já tinha antes desta gravação: o cliente devolve o que leu, e uma âncora
    // que já estava no agregado não é revista pelo que o catálogo diz hoje do ato.
    private static HashSet<(string Fase, string Ato)> AncorasJaDeclaradas(ProcessoSeletivo processo) =>
        [.. processo.CronogramaFases.SelectMany(fase => fase.Produtos
            .Where(p => fase.RegraRecurso is { } regra && p.Id == regra.ProdutoAncoraId)
            .Select(p => (fase.Codigo, p.AtoCodigo)))];

    private async Task<Result> MontarFaseAsync(FaseCronogramaInput input, int indice, CancellationToken cancellationToken)
    {
        _recusas.AddRange(RecusasDosCamposAusentes(input).Select(recusa => ComIndice(recusa, indice)));

        Result<InsumosDaFase> insumos = await ResolverInsumosAsync(input, indice, cancellationToken).ConfigureAwait(false);
        return insumos.IsFailure
            ? Result.ValidationFailure(insumos.Errors)
            : await MontarComInsumosAsync(input, indice, insumos.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> MontarComInsumosAsync(
        FaseCronogramaInput input, int indice, InsumosDaFase insumos, CancellationToken cancellationToken)
    {
        Result<ProdutosConferidos<ProdutoDaFase>> produtos = await _produtos
            .MontarAsync(input, indice, cancellationToken).ConfigureAwait(false);
        if (produtos.IsFailure)
        {
            return Result.ValidationFailure(produtos.Errors);
        }

        await MontarComProdutosAsync(input, indice, insumos, produtos.Value!, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    // As recusas dos produtos e da regra de recurso se acumulam com as da regra de homologação e as da fábrica da fase:
    // nenhuma delas depende da outra, e a resposta as traz juntas.
    private async Task MontarComProdutosAsync(
        FaseCronogramaInput input, int indice, InsumosDaFase insumos, ProdutosConferidos<ProdutoDaFase> produtos, CancellationToken cancellationToken)
    {
        _recusas.AddRange(produtos.Recusas);
        Result<RegraRecursoFase?> regraDeRecurso = await RegraDeRecursoAsync(input, indice, insumos.TipoDeFase.Codigo, produtos, cancellationToken)
            .ConfigureAwait(false);
        _recusas.AddRange(regraDeRecurso.Errors);
        await MontarRegraDeHomologacaoECriarFaseAsync(input, indice, insumos, produtos, regraDeRecurso.Value, cancellationToken).ConfigureAwait(false);
    }

    // A fase é criada com as partes que passaram, a regra de homologação só com as alternativas íntegras, para o domínio
    // julgar o que não depende das recusadas, como o período e o resultado que a regra aponta; a edição não segue com ela.
    // Com produto recusado a fase não é criada, mas a falta do resultado da regra não depende dos produtos e sai junto.
    private async Task MontarRegraDeHomologacaoECriarFaseAsync(
        FaseCronogramaInput input,
        int indice,
        InsumosDaFase insumos,
        ProdutosConferidos<ProdutoDaFase> produtos,
        RegraRecursoFase? regraRecurso,
        CancellationToken cancellationToken)
    {
        (RegraDeHomologacaoDasInscricoes? regraDeHomologacao, IReadOnlyList<FieldError> recusas) = await _regraDeHomologacao
            .MontarAsync(input.RegraDeHomologacao, $"fases[{indice}].regraDeHomologacao", cancellationToken).ConfigureAwait(false);
        _recusas.AddRange(recusas);
        if (produtos.Integros)
        {
            CriarFase(input, indice, insumos, produtos.Produtos, regraRecurso, regraDeHomologacao);
        }
        else if (ConferenciaDaRegraDeHomologacao.ResultadoAusente(regraDeHomologacao) is { } resultadoAusente)
        {
            _recusas.Add(ComIndice(resultadoAusente, indice));
        }
    }

    private async Task<Result<RegraRecursoFase?>> RegraDeRecursoAsync(
        FaseCronogramaInput input, int indice, string faseCodigo, ProdutosConferidos<ProdutoDaFase> produtos, CancellationToken cancellationToken)
    {
        if (input.RegraRecurso is not { } declarada)
        {
            return Result<RegraRecursoFase?>.Success(null);
        }

        Result<RegraRecursoFase> regra = await _regraDeRecurso
            .MontarAsync(declarada, indice, faseCodigo, produtos, input.TiposDeDecisao, cancellationToken).ConfigureAwait(false);
        return regra.IsFailure
            ? Result<RegraRecursoFase?>.ValidationFailure(regra.Errors)
            : Result<RegraRecursoFase?>.Success(regra.Value);
    }

    private async Task<Result<InsumosDaFase>> ResolverInsumosAsync(
        FaseCronogramaInput input, int indice, CancellationToken cancellationToken)
    {
        TipoFaseView? tipoDeFase = await _cadastros.TiposFase
            .ObterPorIdAsync(input.TipoFaseId, cancellationToken).ConfigureAwait(false);
        return tipoDeFase is null
            ? InterrupcaoDaEdicao.Com<InsumosDaFase>($"fases[{indice}].tipoFaseId", new DomainError(
                FaseCronogramaErrorCodes.TipoFaseNaoEncontrado,
                "O tipo de fase escolhido não existe no catálogo ou foi removido."))
            : await ResolverInsumosDaFaseAsync(input, indice, tipoDeFase, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<InsumosDaFase>> ResolverInsumosDaFaseAsync(
        FaseCronogramaInput input, int indice, TipoFaseView tipoDeFase, CancellationToken cancellationToken)
    {
        Result<UnidadeResponsavelSnapshot?> unidade = await UnidadeAsync(input.UnidadeResponsavelId, indice, tipoDeFase, cancellationToken).ConfigureAwait(false);
        if (unidade.IsFailure)
        {
            return Result<InsumosDaFase>.ValidationFailure(unidade.Errors);
        }

        Result<List<BancaMontada<BancaRequerida>>> bancas = await _bancas
            .MontarAsync(input, indice, BancasGravadasDaFase(input.TipoFaseId), cancellationToken).ConfigureAwait(false);
        return bancas.IsFailure
            ? Result<InsumosDaFase>.ValidationFailure(bancas.Errors)
            : Result<InsumosDaFase>.Success(new InsumosDaFase(tipoDeFase, unidade.Value, bancas.Value!));
    }

    // As bancas da fase que a redefinição substitui, achada pelo tipo de fase: a banca que continua com o mesmo tipo mantém a cópia.
    private IReadOnlyCollection<BancaRequerida> BancasGravadasDaFase(Guid tipoFaseId) =>
        _fasesGravadas.FirstOrDefault(fase => fase.TipoFaseOrigemId == tipoFaseId)?.BancasRequeridas ?? [];

    // A unidade é resolvida no cadastro atual a cada definição; a fase sem unidade declarada não consulta o cadastro.
    private async Task<Result<UnidadeResponsavelSnapshot?>> UnidadeAsync(
        Guid? unidadeId, int indice, TipoFaseView tipoDeFase, CancellationToken cancellationToken)
    {
        if (unidadeId is not { } id)
        {
            return Result<UnidadeResponsavelSnapshot?>.Success(null);
        }

        UnidadeResponsavelSnapshot? unidade = await _cadastros.Unidades.ObterAsync(id, cancellationToken).ConfigureAwait(false);
        return unidade is null
            ? InterrupcaoDaEdicao.Com<UnidadeResponsavelSnapshot?>($"fases[{indice}].unidadeResponsavelId", new DomainError(
                FaseCronogramaErrorCodes.UnidadeResponsavelNaoEncontrada,
                $"A unidade responsável escolhida para a fase {new CitacaoDaFase(tipoDeFase.Nome)} não existe no cadastro de unidades ou foi removida. Escolha outra unidade."))
            : Result<UnidadeResponsavelSnapshot?>.Success(unidade);
    }

    private void CriarFase(
        FaseCronogramaInput input,
        int indice,
        InsumosDaFase insumos,
        List<ProdutoDaFase> produtos,
        RegraRecursoFase? regraRecurso,
        RegraDeHomologacaoDasInscricoes? regraDeHomologacao)
    {
        ChaveLocal chave = ChaveDaFase(insumos.TipoDeFase);
        Result<FaseCronograma> fase = FaseCronograma.Criar(
            chave, OrigemDoTipoDeFaseDoCadastro.De(insumos.TipoDeFase),
            new(input.Ordem, input.Inicio, input.Fim, insumos.Unidade) { NoMesmoMomentoDaAnterior = input.NoMesmoMomentoDaAnterior.GetValueOrDefault(), EtapaDePreAnaliseChave = input.EtapaDePreAnaliseChave },
            new(produtos, regraRecurso, input.TiposDeDecisao, regraDeHomologacao),
            [.. insumos.Bancas.Select(static montada => montada.Banca)],
            input.Assinantes);
        Acumular(fase, indice, RecusasDosCamposAusentes(input).Any(), insumos.Bancas);
    }

    private ChaveLocal ChaveDaFase(TipoFaseView tipo)
    {
        FaseCronograma? existente = _fasesGravadas.FirstOrDefault(fase => fase.TipoFaseOrigemId == tipo.Id);
        if (existente is not null)
        {
            return existente.Chave;
        }

        ChaveLocal chave = FormacaoDeChaveLocal.Formar("fase", tipo.Codigo, _chaves);
        _chaves.Adicionar(chave);
        return chave;
    }

    // A ausência do campo obrigatório é recusada ao começar a fase, antes de qualquer outra verificação, pois não depende delas.
    // Quando a fase chega a ser criada, a ausência vale "não" só para conferir as demais regras, e a fase não é adotada.
    private static IEnumerable<FieldError> RecusasDosCamposAusentes(FaseCronogramaInput input) =>
        RecusaDoBooleanoAusente.De(input.NoMesmoMomentoDaAnterior, "noMesmoMomentoDaAnterior", "Informe se a fase acontece no mesmo momento da fase anterior.")
            is { } recusa
            ? [recusa]
            : [];

    private void Acumular(Result<FaseCronograma> fase, int indice, bool campoAusente, List<BancaMontada<BancaRequerida>> bancas)
    {
        if (fase.IsFailure)
        {
            _recusas.AddRange(fase.Errors.Select(erro => ComIndice(erro, indice)));
        }
        else if (!campoAusente)
        {
            _fases.Add(fase.Value!);
            _conferenciasDasBancas.AddRange(bancas.Select(static montada => montada.Conferencia));
        }
    }

    private static FieldError ComIndice(FieldError erro, int indice) => erro.NoCaminhoDoItem($"fases[{indice}]");
}

/// <summary>O que a fase precisa do cadastro antes de seus produtos: o tipo de fase, a unidade e as bancas.</summary>
internal sealed record InsumosDaFase(TipoFaseView TipoDeFase, UnidadeResponsavelSnapshot? Unidade, List<BancaMontada<BancaRequerida>> Bancas);
