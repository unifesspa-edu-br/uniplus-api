namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os cadastros que o teste entrega à conferência da configuração e ao painel de conformidade.</summary>
internal static class CadastrosDeTeste
{
    private static readonly ProtecaoVigenteDasExigencias SemProtecaoVigente = new(
        new Dictionary<string, ClassificacaoDeProtecao>(StringComparer.Ordinal),
        new Dictionary<Guid, ProtecaoDoDocumento>(),
        new HashSet<string>(StringComparer.Ordinal),
        new HashSet<Guid>());

    /// <summary>O catálogo dos fatos citados sem fato algum: serve ao teste cujas regras não dependem da fase nem das dependências do catálogo.</summary>
    public static CatalogoDosFatosCitados SemFatosNoCatalogo { get; } =
        new(new Dictionary<string, string>(StringComparer.Ordinal), [], new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal));

    /// <summary>O catálogo só com os derivados do sistema e as dependências que o mecanismo deles declara, como o catálogo vivo os traz.</summary>
    public static CatalogoDosFatosCitados ComOsDerivadosDoSistema { get; } =
        new(
            new Dictionary<string, string>(StringComparer.Ordinal),
            [],
            DerivadosDoSistema.Dependencias.ToDictionary(static par => par.Key, static par => (IReadOnlyCollection<string>)par.Value, StringComparer.Ordinal));

    private static readonly MotivosEscolhidos SemMotivosEscolhidos = new([], numeroDaVersaoQueNasce: 1);

    /// <summary>Com calendário vigente, com os fatos de modalidade do catálogo, sem tipo de ato único, sem consolidação, sem proteção vigente e sem motivo escolhido: serve ao teste que não tem processo ou cujo processo não declara decisão que exija motivo.</summary>
    public static CadastrosDaConfiguracao Padrao { get; } = Com();

    /// <summary>Os cadastros padrão, com os motivos que cobrem as decisões que o processo declara.</summary>
    public static CadastrosDaConfiguracao Para(ProcessoSeletivo processo) =>
        Com(motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo);

    /// <summary>Usa as referências do processo como regras vigentes nos testes de outras causas.</summary>
    public static CadastrosDaConfiguracao ComRegrasDo(this CadastrosDaConfiguracao cadastros, ProcessoSeletivo processo, string? regraAusente = null)
    {
        var regras = ReferenciasDeRegraDaConfiguracao.De(processo.Declaracao()).Select(x => x.Regra)
            .Where(r => r.Codigo != regraAusente)
            .DistinctBy(r => (r.Codigo, r.Versao))
            .ToDictionary(r => (r.Codigo, r.Versao), r => new RegraDoCatalogoCitada(default, r, default));
        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.FatosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, cadastros.MotivosEscolhidos, cadastros.Historico)
        { Regras = regras, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = cadastros.Precedencias, NomesDasFases = cadastros.NomesDasFases, CatalogoDosFatos = cadastros.CatalogoDosFatos };
    }

    /// <summary>Os mesmos cadastros, com as regras citadas acrescidas às que já tinham; a regra citada nas duas listas fica com a que chega.</summary>
    public static CadastrosDaConfiguracao ComRegras(
        this CadastrosDaConfiguracao cadastros, IReadOnlyDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> regras)
    {
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(regras);

        Dictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> todas = new(cadastros.Regras);
        foreach (KeyValuePair<(string Codigo, string Versao), RegraDoCatalogoCitada> regra in regras)
        {
            todas[regra.Key] = regra.Value;
        }

        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.FatosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, cadastros.MotivosEscolhidos, cadastros.Historico)
        { Regras = todas, NomesDasFases = cadastros.NomesDasFases, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = cadastros.Precedencias, CatalogoDosFatos = cadastros.CatalogoDosFatos };
    }

    /// <summary>Os mesmos cadastros, com a precedência entre fases que o cenário declara.</summary>
    public static CadastrosDaConfiguracao ComPrecedencias(this CadastrosDaConfiguracao cadastros, PrecedenciasDosCadastros precedencias)
    {
        ArgumentNullException.ThrowIfNull(cadastros);

        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.FatosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, cadastros.MotivosEscolhidos, cadastros.Historico)
        { Regras = cadastros.Regras, NomesDasFases = cadastros.NomesDasFases, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = precedencias, CatalogoDosFatos = cadastros.CatalogoDosFatos };
    }

    /// <summary>Os mesmos cadastros, com o catálogo dos fatos citados que o cenário declara.</summary>
    public static CadastrosDaConfiguracao ComCatalogoDosFatos(this CadastrosDaConfiguracao cadastros, CatalogoDosFatosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(cadastros);

        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.FatosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, cadastros.MotivosEscolhidos, cadastros.Historico)
        { Regras = cadastros.Regras, NomesDasFases = cadastros.NomesDasFases, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = cadastros.Precedencias, CatalogoDosFatos = catalogo };
    }

    /// <summary>Os mesmos cadastros, com os motivos escolhidos que o cenário declara no lugar dos que já tinham.</summary>
    public static CadastrosDaConfiguracao ComMotivosEscolhidos(this CadastrosDaConfiguracao cadastros, MotivosEscolhidos motivosEscolhidos)
    {
        ArgumentNullException.ThrowIfNull(cadastros);

        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.FatosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, motivosEscolhidos, cadastros.Historico)
        { Regras = cadastros.Regras, NomesDasFases = cadastros.NomesDasFases, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = cadastros.Precedencias, CatalogoDosFatos = cadastros.CatalogoDosFatos };
    }

    /// <summary>Os cadastros padrão, trocando só o que o cenário declara.</summary>
    public static CadastrosDaConfiguracao Com(
        ContextoDeContagemDePrazos? contagemDePrazos = null,
        FatosDeModalidade? fatosDeModalidade = null,
        TiposDeAtoUnicosPorObjeto? tiposDeAtoUnicos = null,
        CorretoresDasEtapas? corretores = null,
        ProtecaoVigenteDasExigencias? protecao = null,
        MotivosEscolhidos? motivosEscolhidos = null,
        FatosDasVersoesPublicadas? fatosDasVersoesPublicadas = null) => new(
            contagemDePrazos ?? ContagemDePrazosDeTeste.ComCalendarioVigente,
            fatosDeModalidade ?? FatosDeModalidadeDeTeste.DoCatalogo,
            tiposDeAtoUnicos ?? TiposDeAtoUnicosDeTeste.Nenhum,
            corretores ?? CorretoresDeTeste.SemConsolidacao,
            protecao ?? SemProtecaoVigente,
            motivosEscolhidos ?? SemMotivosEscolhidos,
            HistoricoDasVersoesPublicadas.Lido(fatosDasVersoesPublicadas))
        { MunicipiosDoGeo = MunicipiosConferidosNoGeo.Nenhum, Precedencias = PrecedenciasDosCadastros.Lidas([]), CatalogoDosFatos = ComOsDerivadosDoSistema };
}
