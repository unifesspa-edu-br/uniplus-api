namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as opções da configuração que será congelada contra os cadastros vivos.</summary>
internal static class ConferenciaDasOpcoesAoCongelar
{
    internal static IEnumerable<FieldError> Declaracoes(ContextoDaConferencia contexto) =>
        PorDado(contexto, static (c, dado, catalogo) => DeclaracoesDoDado(c, dado, catalogo));

    private static IEnumerable<FieldError> DeclaracoesDoDado(ContextoDaConferencia contexto, OpcoesDoDado dado, DadoDoCatalogoParaOpcoes? catalogo)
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

    internal static IEnumerable<FieldError> Conjunto(ContextoDaConferencia contexto) =>
    [
        .. PorDado(contexto, static (c, dado, catalogo) =>
        [
            .. CodigoRecusado(c, dado) ? [] : RegrasDasOpcoesDoDado.OpcoesRetiradasSemReferencia(c.Configuracao, dado, catalogo?.Agregados ?? []),
            .. RegrasDasOpcoesDoDado.EdicoesDoEnemPermitidasNoProcesso(c.Configuracao, dado.DadoCodigo),
        ]),
        .. Ausentes(contexto).SelectMany(campo => ReferenciasSemConfiguracao(contexto, campo)),
    ];

    private static IEnumerable<FieldError> ReferenciasSemConfiguracao(ContextoDaConferencia contexto, DadoColetado campo) =>
        RegrasDasOpcoesDoDado.OpcoesRetiradasSemReferencia(contexto.Configuracao, new(campo.DadoCodigo, [], null, null),
            contexto.Cadastros.DadosParaOpcoes.GetValueOrDefault(campo.DadoCodigo)?.Agregados ?? [])
            .Select(erro => erro with
            {
                Field = "coleta.opcoesDosDados",
                Error = erro.Error with { Message = $"Uma condição ou regra ainda usa uma opção do dado {contexto.Cadastros.DadosParaOpcoes.GetValueOrDefault(campo.DadoCodigo)?.Nome ?? campo.DadoCodigo} sem configuração de opções." },
            });

    private static IEnumerable<DadoColetado> Ausentes(ContextoDaConferencia contexto) =>
        contexto.Configuracao.Coleta.Campos.Where(campo => campo.OrigemValores == OrigemValoresColeta.OpcoesDoProcesso
            && !AtendimentoEspecializado.GereOpcoesDoDado(campo.DadoCodigo)
            && !contexto.Configuracao.Coleta.OpcoesDosDados.Any(dado => dado.DadoCodigo == campo.DadoCodigo))
            .DistinctBy(static campo => campo.DadoCodigo, StringComparer.Ordinal);

    private static IEnumerable<FieldError> Relacoes(ContextoDaConferencia contexto, OpcoesDoDado dado) =>
    [
        .. RegrasDasOpcoesDoDado.MinimaCabeNaMaxima(dado),
        .. CodigoRecusado(contexto, dado) ? [] : RegrasDasOpcoesDoDado.MaximaCabeNasOpcoes(dado),
    ];

    private static bool CodigoRecusado(ContextoDaConferencia contexto, OpcoesDoDado dado)
    {
        int indice = contexto.Configuracao.Coleta.OpcoesDosDados.ToList().IndexOf(dado);
        int origem = contexto.Configuracao.Origem.PosicaoDeOrigem("coleta.opcoesDosDados", indice);
        string prefixo = $"coleta.opcoesDosDados[{origem}].opcoes[";
        return contexto.Configuracao.Origem.PartesRecusadas.Any(parte => parte.Caminho.StartsWith(prefixo, StringComparison.Ordinal)
            && FormaDasOpcoes.RecusaDoCodigo(parte.Causa));
    }

    internal static IEnumerable<FieldError> Completude(ContextoDaConferencia contexto)
    {
        IEnumerable<FieldError> declaradas = PorDado(contexto, static (c, dado, catalogo) =>
            c.Configuracao.Coleta.Campos.Any(campo => campo.DadoCodigo == dado.DadoCodigo && campo.OrigemValores == OrigemValoresColeta.OpcoesDoProcesso)
                ? CompletudeDoDado(c, dado, catalogo) : []);
        return declaradas.Concat(Ausentes(contexto).SelectMany(campo => RegrasDasOpcoesDoDado.OpcoesCompletasParaPublicar(
            new OpcoesDoDado(campo.DadoCodigo, [], null, null), contexto.Cadastros.DadosParaOpcoes.TryGetValue(campo.DadoCodigo, out DadoDoCatalogoParaOpcoes? catalogo)
                && catalogo.AceitaVariosValores).Take(1).Select(static erro => erro with { Field = "coleta.opcoesDosDados" })));
    }

    private static IEnumerable<FieldError> CompletudeDoDado(ContextoDaConferencia contexto, OpcoesDoDado dado, DadoDoCatalogoParaOpcoes? catalogo) =>
        RegrasDasOpcoesDoDado.OpcoesCompletasParaPublicar(dado, catalogo?.AceitaVariosValores == true)
            .Where(erro => erro.Field != RegrasDasOpcoesDoDado.CampoDasOpcoes || !CodigoRecusado(contexto, dado));

    private static IEnumerable<FieldError> PorDado(ContextoDaConferencia contexto,
        Func<ContextoDaConferencia, OpcoesDoDado, DadoDoCatalogoParaOpcoes?, IEnumerable<FieldError>> conferir) =>
        contexto.Configuracao.Coleta.OpcoesDosDados.SelectMany((dado, indice) =>
            conferir(contexto, dado, contexto.Cadastros.DadosParaOpcoes.GetValueOrDefault(dado.DadoCodigo))
                .Select(erro => erro.NoCaminhoDoItem($"coleta.opcoesDosDados[{indice}]")));
}
