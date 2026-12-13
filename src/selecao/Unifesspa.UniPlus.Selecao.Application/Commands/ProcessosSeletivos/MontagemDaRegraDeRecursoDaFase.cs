namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.Cronograma;
using Domain.ProcessosSeletivos.Recursos;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Monta a regra de recurso de uma fase. A regra referenciada é resolvida pelo mesmo
/// <see cref="IRegraCatalogoReader"/> das demais definições, e a referência sai dos valores RESOLVIDOS do
/// catálogo, nunca ecoados do payload: é o que faz o hash bater por construção.
/// </summary>
internal sealed class MontagemDaRegraDeRecursoDaFase(
    IRegraCatalogoReader regraCatalogoReader,
    AtosConsultadosNaEdicao atos,
    IReadOnlySet<(string Fase, string Ato)> ancorasJaDeclaradas,
    bool processoTemNotaDoEnem)
{
    private readonly ConferenciaDaAncoraDoRecurso _conferenciaDaAncora = new(atos);

    private readonly DeclaracaoDosProcedimentosDeRecurso _procedimentos = new(
        regraCatalogoReader.ObterAsync,
        CodigosDoProcedimentoDeRecurso.DaFase);

    /// <summary>
    /// A regra de recurso que a fase declara; a recusa se acumula com as das demais partes da fase. A regra do catálogo, o ato
    /// de que o prazo corre, os parâmetros e os procedimentos não dependem uns dos outros, e as recusas de todos saem juntas,
    /// nessa ordem (ADR-0167).
    /// </summary>
    public async Task<Result<RegraRecursoFase>> MontarAsync(
        RegraRecursoFaseInput declarada,
        int indice,
        string faseCodigo,
        ProdutosConferidos<ProdutoDaFase> produtos,
        IReadOnlyList<string?>? tiposDeDecisao,
        CancellationToken cancellationToken)
    {
        string campo = $"fases[{indice}].regraRecurso";
        ProdutoDaFase? ancora = ProdutoAncora(produtos.Produtos, declarada.AtoAncoraCodigo!);
        Result<ReferenciaRegra> referencia = await ReferenciaAsync(declarada, campo, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> daAncora = await RecusasDaAncoraAsync(ancora, produtos, indice, faseCodigo, cancellationToken)
            .ConfigureAwait(false);
        Result<ProcedimentosDeRecurso> procedimentos = await _procedimentos
            .DeclararAsync(declarada.Procedimentos, ContextoDosProcedimentos(tiposDeDecisao), $"{campo}.procedimentos", cancellationToken)
            .ConfigureAwait(false);
        return Juntar(campo, referencia, daAncora, Criada(declarada, referencia, ancora, procedimentos), procedimentos);
    }

    private static Result<RegraRecursoFase> Juntar(
        string campo,
        Result<ReferenciaRegra> referencia,
        IReadOnlyList<FieldError> daAncora,
        (RegraRecursoFase? Regra, IReadOnlyList<FieldError> Recusas) criada,
        Result<ProcedimentosDeRecurso> procedimentos)
    {
        List<FieldError> recusas =
            [.. referencia.Errors, .. daAncora, .. criada.Recusas.Select(erro => erro.NoCaminhoDe(campo)), .. procedimentos.Errors];
        return recusas.Count > 0
            ? Result<RegraRecursoFase>.ValidationFailure(recusas)
            : Result<RegraRecursoFase>.Success(criada.Regra!);
    }

    // Sem a referência ou sem os procedimentos não há regra a criar, mas os parâmetros continuam conferidos: não dependem de nenhum dos dois.
    private static (RegraRecursoFase? Regra, IReadOnlyList<FieldError> Recusas) Criada(
        RegraRecursoFaseInput declarada,
        Result<ReferenciaRegra> referencia,
        ProdutoDaFase? ancora,
        Result<ProcedimentosDeRecurso> procedimentos)
    {
        if (referencia.IsFailure || procedimentos.IsFailure)
        {
            return (null, RegraRecursoFase.RecusasDosParametros(ParametrosDeclarados(declarada)));
        }

        Result<RegraRecursoFase> regra = RegraRecursoFase.Criar(
            referencia.Value!, ParametrosDeclarados(declarada), ancora?.Id ?? Guid.Empty, procedimentos.Value);
        return (regra.Value, regra.Errors);
    }

    // O ato encontrado é conferido no catálogo; o que não aponta resultado preliminar da fase é recusado pelo mesmo predicado
    // que a fase usa, aqui, para sair mesmo com a regra recusada. Com produto recusado a lista não é a que o autor escreveu, e a
    // âncora não é julgada sobre ela, como na fase.
    private async Task<IReadOnlyList<FieldError>> RecusasDaAncoraAsync(
        ProdutoDaFase? ancora, ProdutosConferidos<ProdutoDaFase> produtos, int indice, string faseCodigo, CancellationToken cancellationToken)
    {
        if (ancora is not null)
        {
            return await RecusasDoAtoAsync(ancora, $"fases[{indice}].regraRecurso", faseCodigo, cancellationToken).ConfigureAwait(false);
        }

        return produtos.Integros && AncoraDoRecursoDaFase.Violacao(produtos.Produtos, Guid.Empty) is { } violacao
            ? [violacao.NoCaminhoDe($"fases[{indice}]")]
            : [];
    }

    private async Task<IReadOnlyList<FieldError>> RecusasDoAtoAsync(
        ProdutoDaFase ancora, string campo, string faseCodigo, CancellationToken cancellationToken)
    {
        DomainError? recusa = await _conferenciaDaAncora.ConferirAsync(
            ancora.AtoCodigo, RotuloDoDonoDaAncora.DaFase,
            atoCodigo => ancorasJaDeclaradas.Contains((faseCodigo, atoCodigo)),
            (atoCodigo, token) => atos.Congelados.AncoraDaFaseJaPublicadaAsync(faseCodigo, atoCodigo, token),
            cancellationToken).ConfigureAwait(false);
        return recusa is null ? [] : [new FieldError($"{campo}.atoAncoraCodigo", recusa)];
    }

    // O lugar do período de recurso é a própria fase: ela declara os tipos de decisão que produz, e o produtor fase não tem itens de
    // avaliação. A área do ENEM vale em qualquer período de recurso do processo que importa a nota do ENEM.
    private ContextoDosProcedimentosDeRecurso ContextoDosProcedimentos(IReadOnlyList<string?>? tiposDeDecisao) => new(
        TiposDeDecisaoDeclarados.Aceitos(tiposDeDecisao),
        new HashSet<Guid>(),
        processoTemNotaDoEnem);

    private async Task<Result<ReferenciaRegra>> ReferenciaAsync(
        RegraRecursoFaseInput declarada, string campo, CancellationToken cancellationToken)
    {
        RegraCatalogo? regra = await regraCatalogoReader
            .ObterAsync(declarada.RegraCodigo!, declarada.RegraVersao!, cancellationToken).ConfigureAwait(false);
        if (regra is null
            || regra.Tipo != TipoRegra.RegraPrazoRecurso
            || regra.Codigo != RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo())
        {
            return Result<ReferenciaRegra>.ValidationFailure([new FieldError($"{campo}.regraCodigo", new DomainError(
                "RegraRecursoFase.RegraCatalogoInvalida",
                "A regra indicada não é a regra de prazo de recurso iniciado pela publicação de um ato."))]);
        }

        return Result<ReferenciaRegra>.Success(regra.Referencia());
    }

    // A âncora é resolvida DENTRO dos produtos desta fase: o mesmo tipo de ato pode ser publicado por outra fase, e é a
    // identidade da linha, não o código, que diz de qual publicação o prazo conta. Quando o código não corresponde a
    // produto algum, a âncora fica vazia e o domínio recusa nomeando os preliminares disponíveis.
    // Entre os PRELIMINARES: a fase publica o mesmo ato em dois papéis, e é da publicação preliminar que o
    // prazo corre. Buscar só pelo código devolveria o definitivo quando ele viesse primeiro, e a fase seria
    // recusada por ancorar onde não se pode.
    private static ProdutoDaFase? ProdutoAncora(IReadOnlyList<ProdutoDaFase> produtos, string atoAncoraCodigo) =>
        produtos.FirstOrDefault(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar
            && string.Equals(p.AtoCodigo, atoAncoraCodigo, StringComparison.Ordinal));

    private static ParametrosDeclaradosDoRecurso ParametrosDeclarados(RegraRecursoFaseInput declarada) =>
        new(
            new PrazoDeclarado(declarada.PrazoValor, declarada.PrazoUnidade),
            declarada.AdmiteInstanciaSuperior,
            new PrazoDeclarado(declarada.PrazoSegundaInstanciaValor, declarada.PrazoSegundaInstanciaUnidade),
            declarada.EfeitoSuspensivo,
            declarada.QuemPodeRecorrer,
            declarada.GuardaDaVaga,
            declarada.FormularioCodigo)
        {
            FormaDeAberturaDoRecurso = declarada.FormaDeAberturaDoRecurso,
        };
}
