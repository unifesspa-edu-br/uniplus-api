namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os prazos de recurso da etapa. A regra que o catálogo não tem, ou que não é de prazo de recurso, e os parâmetros que o
/// domínio recusa deixam o recurso de fora inteiro e vira parte recusada da lista de recursos da etapa. O procedimento que a leitura
/// omite também deixa a lista com parte recusada, porque a cobertura dos procedimentos lê o recurso inteiro. A publicação de
/// referência se acha entre os atos preliminares da própria etapa; a que não se acha fica sem referência. Com parte recusada na
/// lista, a publicação de referência é conferida aqui, sobre todos os recursos que o documento traz, porque a declaração da etapa
/// não vê os que a leitura retirou. Os procedimentos de cada recurso, inclusive do retirado, seguem com os dados aceitos para a
/// conferência dos procedimentos de recurso.
/// </summary>
internal static class LeituraDosRecursosDaEtapa
{
    internal static ValorLido<RecursosLidosDaEtapa> Ler(
        EtapaNoDocumento etapa,
        ValorLido<IReadOnlyList<(ProdutoDaEtapa Item, int PosicaoNoDocumento)>> produtos,
        TipoEtapaSnapshot? tipo,
        IReadOnlyDictionary<string, Guid> itensPelaChave,
        CadastrosCitadosNoDocumento cadastros)
    {
        ArgumentNullException.ThrowIfNull(etapa);
        ArgumentNullException.ThrowIfNull(produtos);
        ArgumentNullException.ThrowIfNull(itensPelaChave);
        ArgumentNullException.ThrowIfNull(cadastros);

        ProdutoDaEtapa[] aceitos = [.. produtos.Valor.Select(static par => par.Item)];
        RecursoDoDocumento[] lidos = [.. etapa.Recursos.Select(recurso => Recurso(recurso, aceitos, itensPelaChave, cadastros))];
        RecusaDaParte[] recusas = [.. lidos.SelectMany(static lido => lido.Lido.Recusas)];
        Publicacoes publicacoes = new(aceitos, produtos.Recusas.Count > 0, tipo, [.. lidos.Select(static lido => lido.Publicacao)]);

        return new(Resultado(lidos), [.. recusas, .. RecusasDaListaInteira(recusas.Length > 0, publicacoes)]);
    }

    private static RecursosLidosDaEtapa Resultado(IReadOnlyList<RecursoDoDocumento> lidos) => new(
        [.. lidos.Where(static lido => lido.Lido.Valor is not null).Select(static lido => lido.Lido.Valor!)],
        [.. lidos.Select(static lido => lido.Procedimentos)]);

    // Sem parte recusada a declaração da etapa confere a lista; sem tipo de etapa a etapa inteira já foi recusada.
    private static IEnumerable<RecusaDaParte> RecusasDaListaInteira(bool listaComParteRecusada, Publicacoes publicacoes) =>
        !listaComParteRecusada || publicacoes.Tipo is not { } tipo
            ? []
            : JanelasRecursaisDaEtapa
                .NaListaDosRecursos(publicacoes.Produtos, publicacoes.ProdutosComParteRecusada, tipo.NotaDeOrigemNoEnem, publicacoes.DosRecursos)
                .Select(static erro => new RecusaDaParte(EtapaDeclarada.ListaDosRecursos, EtapaDeclarada.ListaDosRecursos, null, null, erro));

    private static RecursoDoDocumento Recurso(
        RecursoDaEtapaNoDocumento recurso,
        IReadOnlyList<ProdutoDaEtapa> produtos,
        IReadOnlyDictionary<string, Guid> itensPelaChave,
        CadastrosCitadosNoDocumento cadastros)
    {
        string campo = $"{EtapaDeclarada.ListaDosRecursos}[{recurso.PosicaoNoDocumento}]";
        ValorLido<IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)>> procedimentos = Procedimentos(recurso, campo, itensPelaChave, cadastros);
        RegraDoCatalogoCitada? regra = cadastros.Regra(recurso.Regra.Regra.Codigo, recurso.Regra.Regra.Versao);
        ValorLido<RecursoLido?> lido = regra is { Tipo: TipoRegra.RegraPrazoRecurso }
            ? Montado(recurso, campo, regra.Referencia, produtos, procedimentos)
            : new(null, [.. RecusasSemARegra(recurso, campo), .. procedimentos.Recusas]);
        ProcedimentosInformadosDoRecurso informados = new(
            recurso.PosicaoNoDocumento, LeituraDosProcedimentosDeRecurso.Informados(recurso.Regra.Procedimentos, itensPelaChave, cadastros));

        return new(lido, ProdutoDeReferencia(recurso, produtos), informados);
    }

    // A recusa do procedimento fica na lista de recursos da etapa, que é o que as conferências por etapa sabem consultar.
    private static ValorLido<IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)>> Procedimentos(
        RecursoDaEtapaNoDocumento recurso, string campo, IReadOnlyDictionary<string, Guid> itensPelaChave, CadastrosCitadosNoDocumento cadastros)
    {
        ValorLido<IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)>> lidos = LeituraDosProcedimentosDeRecurso.Ler(
            recurso.Regra.Procedimentos, $"{campo}.procedimentos", recurso.PosicaoNoDocumento, CodigosDoProcedimentoDeRecurso.DaEtapa, itensPelaChave, cadastros);

        return lidos with { Recusas = [.. lidos.Recusas.Select(static recusa => recusa with { Parte = EtapaDeclarada.ListaDosRecursos })] };
    }

    private static ValorLido<RecursoLido?> Montado(
        RecursoDaEtapaNoDocumento recurso,
        string campo,
        ReferenciaRegra regra,
        IReadOnlyList<ProdutoDaEtapa> produtos,
        ValorLido<IReadOnlyList<(ProcedimentoDeRecursoDeclarado Item, int PosicaoNoDocumento)>> procedimentos)
    {
        Result<RecursoDaEtapa> criado = RecursoDaEtapa.Criar(
            regra, recurso.Regra.Parametros, ProdutoDeReferencia(recurso, produtos), ProcedimentosDeRecurso.De(procedimentos.Valor.Select(static par => par.Item)));

        return criado.IsSuccess
            ? new(new RecursoLido(criado.Value!, recurso.PosicaoNoDocumento, procedimentos.Valor), procedimentos.Recusas)
            : new(null, [.. criado.Errors.Select(erro => Recusa(recurso, erro.NoCaminhoDe(campo))), .. procedimentos.Recusas]);
    }

    private static IEnumerable<RecusaDaParte> RecusasSemARegra(RecursoDaEtapaNoDocumento recurso, string campo) =>
    [
        Recusa(recurso, new FieldError($"{campo}.{RecursoDaEtapa.CampoDaRegra}", RecursoDaEtapa.RegraInvalida())),
        .. RecursoDaEtapa.RecusasDosParametros(recurso.Regra.Parametros).Select(erro => Recusa(recurso, erro.NoCaminhoDe(campo))),
    ];

    // O prazo corre da divulgação de um resultado preliminar da própria etapa.
    private static Guid ProdutoDeReferencia(RecursoDaEtapaNoDocumento recurso, IReadOnlyList<ProdutoDaEtapa> produtos) =>
        produtos.FirstOrDefault(produto => EhOPreliminarDeReferencia(produto, recurso))?.Id ?? Guid.Empty;

    private static bool EhOPreliminarDeReferencia(ProdutoDaEtapa produto, RecursoDaEtapaNoDocumento recurso) =>
        produto.Papel == PapelDaPublicacaoPrevista.Preliminar
        && string.Equals(produto.AtoCodigo, recurso.Regra.AtoAncoraCodigo, StringComparison.Ordinal);

    private static RecusaDaParte Recusa(RecursoDaEtapaNoDocumento recurso, FieldError erro) =>
        new(EtapaDeclarada.ListaDosRecursos, erro.Field!, recurso.PosicaoNoDocumento, null, erro.Error);

    /// <summary>O recurso como a leitura o deixou, a publicação de referência dele e os procedimentos com os dados aceitos.</summary>
    private sealed record RecursoDoDocumento(ValorLido<RecursoLido?> Lido, Guid Publicacao, ProcedimentosInformadosDoRecurso Procedimentos);

    /// <summary>Os produtos aceitos da etapa, se a lista deles teve parte recusada, o tipo da etapa e a publicação de cada recurso.</summary>
    private sealed record Publicacoes(
        IReadOnlyList<ProdutoDaEtapa> Produtos, bool ProdutosComParteRecusada, TipoEtapaSnapshot? Tipo, IReadOnlyList<Guid> DosRecursos);
}
