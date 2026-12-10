namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as opções da configuração que será congelada contra os cadastros vivos.</summary>
public static class ConferenciaDasOpcoesAoCongelar
{
    internal static IEnumerable<FieldError> Declaracoes(ContextoDaConferencia contexto) => Declaracoes(new ContextoDasOpcoes(contexto.Configuracao, contexto.Cadastros.DadosParaOpcoes));

    internal static IEnumerable<FieldError> Declaracoes(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> dados) =>
        Declaracoes(new ContextoDasOpcoes(configuracao, dados));

    private static IEnumerable<FieldError> Declaracoes(ContextoDasOpcoes contexto) =>
        PorDado(contexto, static (c, dado, catalogo) => DeclaracoesDoDado(c, dado, catalogo));

    private static IEnumerable<FieldError> DeclaracoesDoDado(ContextoDasOpcoes contexto, OpcoesDoDado dado, DadoDoCatalogoParaOpcoes? catalogo)
    {
        FieldError[] limites = [.. RegrasDasOpcoesDoDado.LimitesSoEmDadoDeVariosValores(dado, catalogo)];
        return
        [
            .. RegrasDasOpcoesDoDado.OrigemDasOpcoesCompativel(dado.DadoCodigo, catalogo), .. limites,
            .. RegrasDasOpcoesDoDado.EdicoesComAnoELeiaute(dado, CatalogoDeLeiautesDoInep.Padrao),
            .. limites.Length == 0 ? RegrasDasOpcoesDoDado.LimitesValidos(dado) : [],
            .. RegrasDasOpcoesDoDado.CodigosSemRepeticao(dado.Opcoes),
            .. limites.Length == 0 ? Relacoes(contexto, dado) : [],
        ];
    }

    internal static IEnumerable<FieldError> Conjunto(ContextoDaConferencia contexto) => Conjunto(new ContextoDasOpcoes(contexto.Configuracao, contexto.Cadastros.DadosParaOpcoes));

    internal static IEnumerable<FieldError> Conjunto(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> dados) =>
        Conjunto(new ContextoDasOpcoes(configuracao, dados));

    private static IEnumerable<FieldError> Conjunto(ContextoDasOpcoes contexto) =>
    [
        .. PorDado(contexto, static (c, dado, catalogo) =>
        [
            .. CodigoRecusado(c, dado) ? [] : RegrasDasOpcoesDoDado.OpcoesRetiradasSemReferencia(c.Configuracao, dado, catalogo?.Agregados ?? []),
            .. RegrasDasOpcoesDoDado.EdicoesDoEnemPermitidasNoProcesso(c.Configuracao, dado.DadoCodigo),
        ]),
        .. Ausentes(contexto).SelectMany(campo => ReferenciasSemConfiguracao(contexto, campo)),
    ];

    private static IEnumerable<FieldError> ReferenciasSemConfiguracao(ContextoDasOpcoes contexto, DadoColetado campo) =>
        RegrasDasOpcoesDoDado.OpcoesRetiradasSemReferencia(contexto.Configuracao, new(campo.DadoCodigo, [], null, null),
            contexto.DadosParaOpcoes.GetValueOrDefault(campo.DadoCodigo)?.Agregados ?? [])
            .Select(erro => erro with
            {
                Field = "coleta.opcoesDosDados",
                Error = erro.Error with { Message = $"Uma condição ou regra ainda usa uma opção {IdentificacaoDoDadoComDe(contexto.DadosParaOpcoes.GetValueOrDefault(campo.DadoCodigo))} sem configuração de opções." },
            });

    private static IEnumerable<DadoColetado> Ausentes(ContextoDasOpcoes contexto) =>
        contexto.Configuracao.Coleta.Campos.Where(campo => campo.OrigemValores == OrigemValoresColeta.OpcoesDoProcesso
            && !AtendimentoEspecializado.GereOpcoesDoDado(campo.DadoCodigo)
            && !contexto.Configuracao.Coleta.OpcoesDosDados.Any(dado => dado.DadoCodigo == campo.DadoCodigo))
            .DistinctBy(static campo => campo.DadoCodigo, StringComparer.Ordinal);

    private static IEnumerable<FieldError> Relacoes(ContextoDasOpcoes contexto, OpcoesDoDado dado) =>
    [
        .. RegrasDasOpcoesDoDado.MinimaCabeNaMaxima(dado),
        .. CodigoRecusado(contexto, dado) ? [] : RegrasDasOpcoesDoDado.MaximaCabeNasOpcoes(dado),
    ];

    private static bool CodigoRecusado(ContextoDasOpcoes contexto, OpcoesDoDado dado)
    {
        int indice = contexto.Configuracao.Coleta.OpcoesDosDados.ToList().IndexOf(dado);
        int origem = contexto.Configuracao.Origem.PosicaoDeOrigem("coleta.opcoesDosDados", indice);
        string prefixo = $"coleta.opcoesDosDados[{origem}].opcoes[";
        return contexto.Configuracao.Origem.PartesRecusadas.Any(parte => parte.Caminho.StartsWith(prefixo, StringComparison.Ordinal)
            && FormaDasOpcoes.RecusaDoCodigo(parte.Causa));
    }

    internal static IEnumerable<FieldError> Completude(ContextoDaConferencia contexto) => Completude(new ContextoDasOpcoes(contexto.Configuracao, contexto.Cadastros.DadosParaOpcoes));

    private static IEnumerable<FieldError> Completude(ContextoDasOpcoes contexto)
    {
        IEnumerable<FieldError> declaradas = PorDado(contexto, static (c, dado, catalogo) =>
            c.Configuracao.Coleta.Campos.Any(campo => campo.DadoCodigo == dado.DadoCodigo && campo.OrigemValores == OrigemValoresColeta.OpcoesDoProcesso)
                ? CompletudeDoDado(c, dado, catalogo) : []);
        return declaradas.Concat(Ausentes(contexto).SelectMany(campo => RegrasDasOpcoesDoDado.OpcoesCompletasParaPublicar(
            new OpcoesDoDado(campo.DadoCodigo, [], null, null), contexto.DadosParaOpcoes.TryGetValue(campo.DadoCodigo, out DadoDoCatalogoParaOpcoes? catalogo)
                && catalogo.AceitaVariosValores).Select(erro => erro with
                {
                    Field = "coleta.opcoesDosDados",
                    Error = erro.Error with { Message = $"Para {IdentificacaoDoDado(catalogo)}, preencha {NomeDaPropriedade(erro.Field)}." },
                })));
    }

    private static string IdentificacaoDoDado(DadoDoCatalogoParaOpcoes? catalogo) =>
        catalogo is null ? "um dado que não está mais no catálogo" : $"o dado {catalogo.Nome}";

    private static string IdentificacaoDoDadoComDe(DadoDoCatalogoParaOpcoes? catalogo) =>
        catalogo is null ? "de um dado que não está mais no catálogo" : $"do dado {catalogo.Nome}";

    private static string NomeDaPropriedade(string? campo) => campo switch
    {
        RegrasDasOpcoesDoDado.CampoDasOpcoes => "as opções",
        RegrasDasOpcoesDoDado.CampoDaMinima => "a quantidade mínima de escolhas",
        RegrasDasOpcoesDoDado.CampoDaMaxima => "a quantidade máxima de escolhas",
        _ => throw new ArgumentOutOfRangeException(nameof(campo)),
    };

    private static IEnumerable<FieldError> CompletudeDoDado(ContextoDasOpcoes contexto, OpcoesDoDado dado, DadoDoCatalogoParaOpcoes? catalogo) =>
        RegrasDasOpcoesDoDado.OpcoesCompletasParaPublicar(dado, catalogo?.AceitaVariosValores == true)
            .Where(erro => erro.Field != RegrasDasOpcoesDoDado.CampoDasOpcoes || !CodigoRecusado(contexto, dado));

    private static IEnumerable<FieldError> PorDado(ContextoDasOpcoes contexto,
        Func<ContextoDasOpcoes, OpcoesDoDado, DadoDoCatalogoParaOpcoes?, IEnumerable<FieldError>> conferir) =>
        contexto.Configuracao.Coleta.OpcoesDosDados.SelectMany((dado, indice) =>
            conferir(contexto, dado, contexto.DadosParaOpcoes.GetValueOrDefault(dado.DadoCodigo))
                .Select(erro => (erro with
                {
                    Error = erro.Error with { Message = $"Para {IdentificacaoDoDado(contexto.DadosParaOpcoes.GetValueOrDefault(dado.DadoCodigo))}: {erro.Error.Message}" },
                }).NoCaminhoDoItem($"coleta.opcoesDosDados[{indice}]")));
    /// <summary>As causas das opções na mesma ordem da conferência do congelamento.</summary>
    public static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> dados)
    {
        ContextoDasOpcoes contexto = new(configuracao, dados);
        return [.. Declaracoes(contexto), .. Conjunto(contexto), .. Completude(contexto)];
    }

    private sealed record ContextoDasOpcoes(ConfiguracaoDeclarada Configuracao, IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> DadosParaOpcoes);
}
