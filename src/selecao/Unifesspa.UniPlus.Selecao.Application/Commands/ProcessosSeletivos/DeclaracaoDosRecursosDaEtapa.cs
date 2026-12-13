namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.Recursos;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

/// <summary>
/// Declara as janelas recursais de uma etapa. O resultado preliminar de que o prazo corre é declarado pelo código do ato e
/// resolvido DENTRO dos produtos desta etapa: contar o prazo da publicação de outra etapa deixa de ser exprimível. Todos os
/// recursos são conferidos, na ordem de posição, e as recusas de cada um se acumulam: a regra, a publicação de referência, os
/// parâmetros e os procedimentos não dependem uns dos outros (ADR-0167).
/// </summary>
internal sealed class DeclaracaoDosRecursosDaEtapa(
    AtosConsultadosNaEdicao atos,
    LeituraMemoizada<(string Codigo, string Versao), RegraCatalogo> regras,
    bool processoTemNotaDoEnem)
{
    private const string RegraCatalogoInvalida = "RecursoDaEtapa.RegraCatalogoInvalida";

    private readonly ConferenciaDaAncoraDoRecurso _conferenciaDaAncora = new(atos);

    private readonly DeclaracaoDosProcedimentosDeRecurso _procedimentos = new(
        (codigo, versao, cancellationToken) => regras.ObterAsync((codigo, versao), cancellationToken),
        CodigosDoProcedimentoDeRecurso.DaEtapa);

    public async Task<Result> DeclararAsync(
        EtapaProcesso etapa,
        EtapaProcessoInput input,
        IReadOnlySet<string> atosJaAncorados,
        CancellationToken cancellationToken)
    {
        List<RecursoConferido> conferidos = [];
        for (int posicao = 0; posicao < input.Recursos.Count; posicao++)
        {
            conferidos.Add(await RecursoAsync(etapa, input, posicao, atosJaAncorados, cancellationToken).ConfigureAwait(false));
        }

        IReadOnlyList<FieldError> daEtapa = etapa.RecusasDasPublicacoesDeReferencia([.. conferidos.Select(static c => c.Publicacao)]);
        List<FieldError> recusas =
        [
            .. conferidos.SelectMany((conferido, posicao) => conferido.Recusas(DaPosicao(daEtapa, posicao))),
            .. daEtapa.Where(static recusa => Duplicada(recusa)),
        ];
        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : etapa.DefinirRecursos([.. conferidos.Select(static c => c.Recurso!)]);
    }

    private static IEnumerable<FieldError> DaPosicao(IReadOnlyList<FieldError> daEtapa, int posicao) =>
        daEtapa.Where(recusa => !Duplicada(recusa)
            && string.Equals(recusa.Field, $"recursos[{posicao}].atoAncoraCodigo", StringComparison.Ordinal));

    private static bool Duplicada(FieldError recusa) =>
        string.Equals(recusa.Error.Code, EtapaProcessoErrorCodes.RecursoDuplicadoNaEtapa, StringComparison.Ordinal);

    private async Task<RecursoConferido> RecursoAsync(
        EtapaProcesso etapa,
        EtapaProcessoInput input,
        int posicao,
        IReadOnlySet<string> atosJaAncorados,
        CancellationToken cancellationToken)
    {
        RecursoDaEtapaInput declarado = input.Recursos[posicao];
        string campo = $"recursos[{posicao}]";
        ProdutoDaEtapa? produtoAncora = ProdutoAncora(etapa, declarado);
        Result<ReferenciaRegra> regra = await ReferenciaDaRegraAsync(declarado, campo, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> daReferencia = await RecusasDaPublicacaoDeReferenciaAsync(
            etapa, declarado.AtoAncoraCodigo, produtoAncora, $"{campo}.atoAncoraCodigo", atosJaAncorados, cancellationToken).ConfigureAwait(false);
        Result<ProcedimentosDeRecurso> procedimentos = await _procedimentos
            .DeclararAsync(declarado.Procedimentos, ContextoDosProcedimentos(etapa, input), $"{campo}.procedimentos", cancellationToken)
            .ConfigureAwait(false);
        (RecursoDaEtapa? recurso, IReadOnlyList<FieldError> parametros) = Criado(declarado, regra, produtoAncora, procedimentos);
        return new RecursoConferido(
            recurso, regra.Errors, daReferencia, [.. parametros.Select(erro => erro.NoCaminhoDe(campo)), .. procedimentos.Errors],
            daReferencia.Count > 0 ? Guid.Empty : produtoAncora?.Id ?? Guid.Empty);
    }

    // Sem a regra ou sem os procedimentos não há recurso a criar, mas os parâmetros continuam conferidos: não dependem de nenhum dos dois.
    private static (RecursoDaEtapa? Recurso, IReadOnlyList<FieldError> Recusas) Criado(
        RecursoDaEtapaInput declarado,
        Result<ReferenciaRegra> regra,
        ProdutoDaEtapa? produtoAncora,
        Result<ProcedimentosDeRecurso> procedimentos)
    {
        if (regra.IsFailure || procedimentos.IsFailure)
        {
            return (null, RecursoDaEtapa.RecusasDosParametros(ParametrosDeclarados(declarado)));
        }

        Result<RecursoDaEtapa> criado = RecursoDaEtapa.Criar(
            regra.Value!, ParametrosDeclarados(declarado), produtoAncora?.Id ?? Guid.Empty, procedimentos.Value);
        return (criado.Value, criado.Errors);
    }

    // Conferido sobre o produto JÁ RESOLVIDO, e não sobre o código cru do payload: um código que não corresponde a resultado
    // preliminar algum da etapa é recusado pela etapa, que nomeia os preliminares disponíveis. Na etapa de nota do ENEM o recurso não
    // cabe de modo algum, e quem diz isso é a regra do processo: pedir aqui o resultado preliminar mandaria o operador na direção errada.
    private async Task<IReadOnlyList<FieldError>> RecusasDaPublicacaoDeReferenciaAsync(
        EtapaProcesso etapa,
        string? atoAncoraCodigo,
        ProdutoDaEtapa? produtoAncora,
        string campo,
        IReadOnlySet<string> atosJaAncorados,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(atoAncoraCodigo))
        {
            return etapa.DeclaraNotaDoEnem ? [] : [new FieldError(campo, PublicacaoDeReferenciaAusente())];
        }

        DomainError? recusa = produtoAncora is null
            ? null
            : await RecusaDoAtoAsync(etapa, produtoAncora, atosJaAncorados, cancellationToken).ConfigureAwait(false);
        return recusa is null ? [] : [new FieldError(campo, recusa)];
    }

    private Task<DomainError?> RecusaDoAtoAsync(
        EtapaProcesso etapa, ProdutoDaEtapa produtoAncora, IReadOnlySet<string> atosJaAncorados, CancellationToken cancellationToken) =>
        _conferenciaDaAncora.ConferirAsync(
            produtoAncora.AtoCodigo,
            RotuloDoDonoDaAncora.DaEtapa(etapa.Nome),
            atosJaAncorados.Contains,
            (atoCodigo, token) => atos.Congelados.AncoraDaEtapaJaPublicadaAsync(etapa.Id, atoCodigo, token),
            cancellationToken);

    private static DomainError PublicacaoDeReferenciaAusente() => new(
        CodigosDeValidacao.Obrigatorio,
        "Informe o resultado preliminar da etapa de cuja divulgação o prazo do recurso corre.");

    // O lugar da janela é a própria etapa: ela declara os tipos de decisão que produz e os itens de avaliação que o alvo
    // pode apontar. A área do ENEM vale em qualquer janela de processo que importa a nota do ENEM. Os tipos vêm do payload,
    // e não da etapa: recusada a declaração dos tipos, a etapa ainda guarda os anteriores.
    private ContextoDosProcedimentosDeRecurso ContextoDosProcedimentos(EtapaProcesso etapa, EtapaProcessoInput input) => new(
        TiposDeDecisaoDeclarados.Aceitos(input.TiposDeDecisao),
        etapa.ItensDeAvaliacao.Select(static item => item.Id).ToHashSet(),
        processoTemNotaDoEnem);

    // Entre os PRELIMINARES, e não entre todos os produtos: a etapa publica o mesmo ato duas vezes, e é do
    // preliminar que a janela corre. Resolver só pelo código devolveria o definitivo quando ele viesse
    // primeiro, e a etapa seria recusada por apontar uma publicação de que o prazo não pode correr.
    private static ProdutoDaEtapa? ProdutoAncora(EtapaProcesso etapa, RecursoDaEtapaInput declarado) =>
        etapa.Produtos.FirstOrDefault(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar
            && string.Equals(p.AtoCodigo, declarado.AtoAncoraCodigo, StringComparison.Ordinal));

    // A referência é montada a partir dos valores RESOLVIDOS do catálogo, nunca ecoados do payload, e a
    // recusa é de validação, nunca exceção: catálogo que não respondeu chega aqui com código em branco, e o
    // cliente precisa da mensagem, não de um 500. O código ou a versão ausente não chega ao catálogo: é recusado no
    // campo, com a mesma recusa da regra que o catálogo não reconhece.
    private async Task<Result<ReferenciaRegra>> ReferenciaDaRegraAsync(
        RecursoDaEtapaInput declarado, string campo, CancellationToken cancellationToken)
    {
        List<FieldError> ausentes = IdentificacaoAusenteDaRegra(declarado, campo);
        if (ausentes.Count > 0)
        {
            return Result<ReferenciaRegra>.ValidationFailure(ausentes);
        }

        RegraCatalogo? regra = await regras.ObterAsync((declarado.RegraCodigo!, declarado.RegraVersao!), cancellationToken)
            .ConfigureAwait(false);
        return RegraDePrazoDoCatalogo(regra, campo);
    }

    // A regra tem de constar do catálogo como regra de prazo de recurso; a que consta segue para a conferência do próprio recurso.
    private static Result<ReferenciaRegra> RegraDePrazoDoCatalogo(RegraCatalogo? regra, string campo) =>
        regra is null || regra.Tipo != TipoRegra.RegraPrazoRecurso
            ? Result<ReferenciaRegra>.ValidationFailure([new FieldError($"{campo}.{RecursoDaEtapa.CampoDaRegra}", new DomainError(
                RegraCatalogoInvalida,
                "A regra informada não consta do catálogo como regra de prazo de recurso."))])
            : RecusaDaReferencia(regra.Referencia(), campo);

    // A regra do catálogo pode ser de prazo de recurso e ainda assim não contar o prazo a partir de uma publicação: quem decide
    // é o próprio recurso, e a recusa sai aqui, no campo da regra, junto das outras recusas da identificação.
    private static Result<ReferenciaRegra> RecusaDaReferencia(ReferenciaRegra referencia, string campo) =>
        RecursoDaEtapa.RecusaDaRegra(referencia) is { } recusa
            ? Result<ReferenciaRegra>.ValidationFailure([new FieldError($"{campo}.{RecursoDaEtapa.CampoDaRegra}", recusa)])
            : Result<ReferenciaRegra>.Success(referencia);

    private static List<FieldError> IdentificacaoAusenteDaRegra(RecursoDaEtapaInput declarado, string campo)
    {
        DomainError recusa = new(RegraCatalogoInvalida, "O código e a versão da regra de prazo de recurso são obrigatórios.");
        List<FieldError> ausentes = [];
        if (string.IsNullOrWhiteSpace(declarado.RegraCodigo))
        {
            ausentes.Add(new($"{campo}.{RecursoDaEtapa.CampoDaRegra}", recusa));
        }

        if (string.IsNullOrWhiteSpace(declarado.RegraVersao))
        {
            ausentes.Add(new($"{campo}.regraVersao", recusa));
        }

        return ausentes;
    }

    private static ParametrosDeclaradosDoRecurso ParametrosDeclarados(RecursoDaEtapaInput declarado) =>
        new(
            new PrazoDeclarado(declarado.PrazoValor, declarado.PrazoUnidade),
            declarado.AdmiteInstanciaSuperior,
            new PrazoDeclarado(declarado.PrazoSegundaInstanciaValor, declarado.PrazoSegundaInstanciaUnidade),
            declarado.EfeitoSuspensivo,
            declarado.QuemPodeRecorrer,
            declarado.GuardaDaVaga,
            declarado.FormularioCodigo)
        {
            FormaDeAberturaDoRecurso = declarado.FormaDeAberturaDoRecurso,
        };

    /// <summary>
    /// O recurso conferido na posição dele: as recusas da regra, da publicação de referência e das demais partes (parâmetros e
    /// procedimentos), e a publicação de referência que a etapa ainda confere (<see cref="Guid.Empty"/> quando não foi encontrada
    /// ou já foi recusada aqui).
    /// </summary>
    private sealed record RecursoConferido(
        RecursoDaEtapa? Recurso,
        IReadOnlyList<FieldError> DaRegra,
        IReadOnlyList<FieldError> DaReferencia,
        IReadOnlyList<FieldError> Demais,
        Guid Publicacao)
    {
        // A recusa da publicação de referência feita aqui prevalece: a da etapa, no mesmo recurso, repetiria a mesma falta.
        public IEnumerable<FieldError> Recusas(IEnumerable<FieldError> daEtapa) =>
            [.. DaRegra, .. DaReferencia.Count > 0 ? DaReferencia : daEtapa, .. Demais];
    }
}
