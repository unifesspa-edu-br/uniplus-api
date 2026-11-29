namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A regra de recurso da fase. A regra que o catálogo não tem, ou que não é a de prazo ancorado em ato, e os parâmetros do prazo que o
/// domínio recusa recusam a regra inteira: a fase fica sem ela e a parte recusada suspende o que depende dela (a âncora, os
/// procedimentos e a pendência da contagem de prazos). O procedimento cuja regra o catálogo não tem, ou cujo alvo a fase não tem,
/// é omitido: a regra é adotada com os procedimentos que ficaram, e a lista de procedimentos suspende a cobertura. A publicação
/// de referência é conferida mesmo com a regra recusada, salvo com publicação da fase recusada. Não confere a coerência dos
/// procedimentos.
/// </summary>
internal static class LeituraDaRegraDeRecursoDaFase
{
    internal static ValorLido<RegraDeRecursoLida> Ler(
        FaseNoDocumento fase, ValorLido<IReadOnlyList<(ProdutoDaFase Item, int PosicaoNoDocumento)>> produtos, CadastrosCitadosNoDocumento cadastros)
    {
        if (fase.RegraDeRecurso is not { } declarada)
        {
            return new(RegraDeRecursoLida.Nenhuma, []);
        }

        ValorLido<RegraDeRecursoLida> lida = RegraEscrita(fase, declarada, produtos, cadastros);
        IReadOnlyList<ProcedimentoDeRecursoInformado> informados =
            LeituraDosProcedimentosDeRecurso.Informados(declarada.Procedimentos, new Dictionary<string, Guid>(), cadastros);

        return lida with { Valor = lida.Valor with { Informados = informados } };
    }

    // A regra do prazo decide se a regra inteira é adotada; os procedimentos recusados se acumulam nos dois casos.
    private static ValorLido<RegraDeRecursoLida> RegraEscrita(
        FaseNoDocumento fase, RegraDeRecursoNoDocumento declarada,
        ValorLido<IReadOnlyList<(ProdutoDaFase Item, int PosicaoNoDocumento)>> produtos, CadastrosCitadosNoDocumento cadastros)
    {
        RegraDoCatalogoCitada? regra = cadastros.Regra(declarada.Regra.Codigo, declarada.Regra.Versao);
        ValorLido<IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)>> procedimentos =
            LeituraDosProcedimentosDeRecurso.Ler(
                declarada.Procedimentos, FaseDeclarada.ListaDosProcedimentosDeRecurso, fase.PosicaoNoDocumento, CodigosDoProcedimentoDeRecurso.DaFase,
                new Dictionary<string, Guid>(), cadastros);
        RecusaDaParte[] recusasDaRegra = [.. RegraInvalida(fase, regra)];
        Guid ancora = produtos.Valor.FirstOrDefault(produto => EhOPreliminarAncora(produto.Item, declarada)).Item?.Id ?? Guid.Empty;
        IReadOnlyList<RecusaDaParte> daPublicacao = RecusaDaPublicacaoDeReferencia(fase, produtos, ancora);

        return recusasDaRegra.Length > 0
            ? RegraRecusada(fase, declarada, [.. recusasDaRegra, .. daPublicacao], procedimentos.Recusas)
            : RegraMontada(fase, declarada, regra!, ancora, daPublicacao, procedimentos);
    }

    // A publicação de referência que não é preliminar da fase é recusada mesmo sem a regra adotada; com publicação da fase
    // recusada, a lista não é a que o autor escreveu, e a referência não é julgada.
    private static IReadOnlyList<RecusaDaParte> RecusaDaPublicacaoDeReferencia(
        FaseNoDocumento fase, ValorLido<IReadOnlyList<(ProdutoDaFase Item, int PosicaoNoDocumento)>> produtos, Guid ancora)
    {
        if (produtos.Recusas.Count > 0)
        {
            return [];
        }

        return AncoraDoRecursoDaFase.Violacao([.. produtos.Valor.Select(static par => par.Item)], ancora) is { } violacao
            ? [Recusa(fase, FaseDeclarada.CampoDaRegraDeRecurso, violacao.Field!, violacao.Error)]
            : [];
    }

    private static ValorLido<RegraDeRecursoLida> RegraRecusada(
        FaseNoDocumento fase, RegraDeRecursoNoDocumento declarada, RecusaDaParte[] recusasDaRegra, IReadOnlyList<RecusaDaParte> procedimentos)
    {
        RecusaDaParte[] parametros = [.. RegraRecursoFase.RecusasDosParametros(declarada.Parametros)
            .Select(erro => Recusa(fase, FaseDeclarada.CampoDaRegraDeRecurso, erro))];
        return new(RegraDeRecursoLida.Nenhuma, [.. recusasDaRegra, .. parametros, .. procedimentos]);
    }

    // A recusa da publicação de referência só sai com a regra não adotada: a regra adotada a leva à conferência da fase.
    private static ValorLido<RegraDeRecursoLida> RegraMontada(
        FaseNoDocumento fase, RegraDeRecursoNoDocumento declarada, RegraDoCatalogoCitada regra, Guid ancora,
        IReadOnlyList<RecusaDaParte> daPublicacao, ValorLido<IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)>> procedimentos)
    {
        ValorLido<RegraRecursoFase?> montada = Montada(fase, declarada, regra, ancora, procedimentos.Valor);
        return montada.Valor is null
            ? new(RegraDeRecursoLida.Nenhuma, [.. daPublicacao, .. montada.Recusas, .. procedimentos.Recusas])
            : new(new(montada.Valor, procedimentos.Valor, null), [.. procedimentos.Recusas]);
    }

    private static ValorLido<RegraRecursoFase?> Montada(
        FaseNoDocumento fase, RegraDeRecursoNoDocumento declarada, RegraDoCatalogoCitada regra, Guid ancora, IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)> procedimentos)
    {
        Result<RegraRecursoFase> criada = RegraRecursoFase.Criar(regra.Referencia, declarada.Parametros, ancora, ProcedimentosDeRecurso.De(procedimentos.Select(static par => par.Item)));

        return criada.IsSuccess ? new(criada.Value, []) : new(null, [.. criada.Errors.Select(erro => Recusa(fase, FaseDeclarada.CampoDaRegraDeRecurso, erro))]);
    }

    // A âncora é um preliminar da própria fase: o mesmo ato pode ser publicado nos dois papéis, e o prazo conta do preliminar.
    private static bool EhOPreliminarAncora(ProdutoDaFase produto, RegraDeRecursoNoDocumento declarada) =>
        produto.Papel == PapelDaPublicacaoPrevista.Preliminar && string.Equals(produto.AtoCodigo, declarada.AtoAncoraCodigo, StringComparison.Ordinal);

    private static IEnumerable<RecusaDaParte> RegraInvalida(FaseNoDocumento fase, RegraDoCatalogoCitada? regra) =>
        regra is { Tipo: TipoRegra.RegraPrazoRecurso } && regra.Referencia.Codigo == RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo()
            ? []
            : [Recusa(fase, FaseDeclarada.CampoDaRegraDeRecurso, $"{FaseDeclarada.CampoDaRegraDeRecurso}.regraCodigo", new DomainError(
                FaseCronogramaErrorCodes.RegraDeRecursoInvalida,
                "A regra indicada não permite contar o prazo de recurso a partir de uma publicação."))];

    private static RecusaDaParte Recusa(FaseNoDocumento fase, string parte, string campo, DomainError erro) =>
        new(parte, campo, fase.PosicaoNoDocumento, null, erro);

    private static RecusaDaParte Recusa(FaseNoDocumento fase, string parte, FieldError erro) =>
        Recusa(fase, parte, erro.NoCaminhoDoItem(parte).Field!, erro.Error);
}
