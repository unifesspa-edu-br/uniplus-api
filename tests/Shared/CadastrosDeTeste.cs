namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os cadastros que o teste entrega à conferência da configuração e ao painel de conformidade.</summary>
internal static class CadastrosDeTeste
{
    internal static readonly ProtecaoVigenteDasExigencias SemProtecaoVigente = new(
        new Dictionary<string, ClassificacaoDeProtecao>(StringComparer.Ordinal),
        new Dictionary<Guid, ProtecaoDoDocumento>(),
        new HashSet<string>(StringComparer.Ordinal),
        new HashSet<Guid>());

    /// <summary>O catálogo dos dados citados sem dado algum: serve ao teste cujas regras não dependem da fase nem das dependências do catálogo.</summary>
    public static CatalogoDosDadosCitados SemDadosNoCatalogo { get; } =
        new(new Dictionary<string, string>(StringComparer.Ordinal), [], new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal));

    /// <summary>O catálogo só com os derivados do sistema e as dependências que o mecanismo deles declara, como o catálogo vivo os traz.</summary>
    public static CatalogoDosDadosCitados ComOsDerivadosDoSistema { get; } =
        new(
            new Dictionary<string, string>(StringComparer.Ordinal),
            [],
            DerivadosDoSistema.Dependencias.ToDictionary(static par => par.Key, static par => (IReadOnlyCollection<string>)par.Value, StringComparer.Ordinal));

    private static readonly MotivosEscolhidos SemMotivosEscolhidos = new([], numeroDaVersaoQueNasce: 1);

    /// <summary>Com calendário vigente, com os dados de modalidade do catálogo, sem tipo de ato único, sem consolidação, sem proteção vigente e sem motivo escolhido: serve ao teste que não tem processo ou cujo processo não declara decisão que exija motivo.</summary>
    public static CadastrosDaConfiguracao Padrao { get; } = Com();

    /// <summary>Os cadastros padrão, com os motivos que cobrem as decisões que o processo declara.</summary>
    public static CadastrosDaConfiguracao Para(ProcessoSeletivo processo) =>
        Com(tiposDeAtoUnicos: TiposDeAtoUnicosDeTeste.Do(processo), motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo);

    public static CadastrosDaConfiguracao ComMunicipios(this CadastrosDaConfiguracao cadastros, MunicipiosConferidosNoGeo municipios) =>
        Copiar(cadastros, municipios: municipios);

    /// <summary>Usa as referências do processo como regras vigentes nos testes de outras causas.</summary>
    public static CadastrosDaConfiguracao ComRegrasDo(this CadastrosDaConfiguracao cadastros, ProcessoSeletivo processo, string? regraAusente = null)
    {
        Dictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> regras = ReferenciasDeRegraDaConfiguracao.De(processo.Declaracao()).Select(referencia => referencia.Regra)
            .Where(regra => regra.Codigo != regraAusente)
            .DistinctBy(regra => (regra.Codigo, regra.Versao))
            .ToDictionary(regra => (regra.Codigo, regra.Versao), regra => RegrasDoPreenchimentoDeTeste.Citada(regra));
        TiposDeAtoUnicosPorObjeto tipos = ReferenceEquals(cadastros.TiposDeAtoUnicos, TiposDeAtoUnicosDeTeste.Nenhum)
            ? TiposDeAtoUnicosDeTeste.Do(processo) : cadastros.TiposDeAtoUnicos;
        return Copiar(cadastros, regras: regras, tiposDeAtoUnicos: tipos);
    }

    private static CadastrosDaConfiguracao Copiar(CadastrosDaConfiguracao cadastros,
        MunicipiosConferidosNoGeo? municipios = null, IReadOnlyDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada>? regras = null,
        TiposDeAtoUnicosPorObjeto? tiposDeAtoUnicos = null, IReadOnlyDictionary<string, DadoDoCandidatoCitado>? dadosDoCandidato = null,
        CadastroDosAssinantes? assinantes = null) =>
        new(cadastros.ContagemDePrazos, cadastros.DadosDeModalidade, tiposDeAtoUnicos ?? cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, cadastros.MotivosEscolhidos, cadastros.Historico)
        {
            DadosDoCandidato = dadosDoCandidato ?? cadastros.DadosDoCandidato,
            Regras = regras ?? cadastros.Regras,
            NomesDasFases = cadastros.NomesDasFases,
            MunicipiosDoGeo = municipios ?? cadastros.MunicipiosDoGeo,
            Precedencias = cadastros.Precedencias,
            Assinantes = assinantes ?? cadastros.Assinantes,
            CatalogoDosDados = cadastros.CatalogoDosDados,
            DadosParaOpcoes = cadastros.DadosParaOpcoes
        };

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

        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.DadosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, cadastros.MotivosEscolhidos, cadastros.Historico)
        { DadosDoCandidato = cadastros.DadosDoCandidato, Regras = todas, NomesDasFases = cadastros.NomesDasFases, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = cadastros.Precedencias, Assinantes = cadastros.Assinantes, CatalogoDosDados = cadastros.CatalogoDosDados, DadosParaOpcoes = cadastros.DadosParaOpcoes };
    }

    /// <summary>Os mesmos cadastros, com a precedência entre fases que o cenário declara.</summary>
    public static CadastrosDaConfiguracao ComPrecedencias(this CadastrosDaConfiguracao cadastros, PrecedenciasDosCadastros precedencias)
    {
        ArgumentNullException.ThrowIfNull(cadastros);

        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.DadosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, cadastros.MotivosEscolhidos, cadastros.Historico)
        { DadosDoCandidato = cadastros.DadosDoCandidato, Regras = cadastros.Regras, NomesDasFases = cadastros.NomesDasFases, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = precedencias, Assinantes = cadastros.Assinantes, CatalogoDosDados = cadastros.CatalogoDosDados, DadosParaOpcoes = cadastros.DadosParaOpcoes };
    }

    /// <summary>Os mesmos cadastros, com o catálogo dos dados citados que o cenário declara.</summary>
    public static CadastrosDaConfiguracao ComCatalogoDosDados(this CadastrosDaConfiguracao cadastros, CatalogoDosDadosCitados catalogo)
    {
        ArgumentNullException.ThrowIfNull(cadastros);

        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.DadosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, cadastros.MotivosEscolhidos, cadastros.Historico)
        { DadosDoCandidato = cadastros.DadosDoCandidato, Regras = cadastros.Regras, NomesDasFases = cadastros.NomesDasFases, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = cadastros.Precedencias, Assinantes = cadastros.Assinantes, CatalogoDosDados = catalogo, DadosParaOpcoes = cadastros.DadosParaOpcoes };
    }

    internal static CadastrosDaConfiguracao ComAssinantes(this CadastrosDaConfiguracao cadastros, CadastroDosAssinantes assinantes) =>
        Copiar(cadastros, assinantes: assinantes);

    public static CadastrosDaConfiguracao ComDadosDoCandidato(this CadastrosDaConfiguracao cadastros, IReadOnlyDictionary<string, DadoDoCandidatoCitado> dados) =>
        Copiar(cadastros, dadosDoCandidato: dados);

    /// <summary>Os mesmos cadastros, com os motivos escolhidos que o cenário declara no lugar dos que já tinham.</summary>
    public static CadastrosDaConfiguracao ComMotivosEscolhidos(this CadastrosDaConfiguracao cadastros, MotivosEscolhidos motivosEscolhidos)
    {
        ArgumentNullException.ThrowIfNull(cadastros);

        return new CadastrosDaConfiguracao(cadastros.ContagemDePrazos, cadastros.DadosDeModalidade, cadastros.TiposDeAtoUnicos,
            cadastros.Corretores, cadastros.Protecao, motivosEscolhidos, cadastros.Historico)
        { DadosDoCandidato = cadastros.DadosDoCandidato, Regras = cadastros.Regras, NomesDasFases = cadastros.NomesDasFases, MunicipiosDoGeo = cadastros.MunicipiosDoGeo, Precedencias = cadastros.Precedencias, Assinantes = cadastros.Assinantes, CatalogoDosDados = cadastros.CatalogoDosDados, DadosParaOpcoes = cadastros.DadosParaOpcoes };
    }

    /// <summary>Os cadastros padrão, trocando só o que o cenário declara.</summary>
    public static CadastrosDaConfiguracao Com(
        ContextoDeContagemDePrazos? contagemDePrazos = null,
        DadosDeModalidade? dadosDeModalidade = null,
        TiposDeAtoUnicosPorObjeto? tiposDeAtoUnicos = null,
        CorretoresDasEtapas? corretores = null,
        ProtecaoVigenteDasExigencias? protecao = null,
        MotivosEscolhidos? motivosEscolhidos = null,
        DadosDasVersoesPublicadas? dadosDasVersoesPublicadas = null) => new(
            contagemDePrazos ?? ContagemDePrazosDeTeste.ComCalendarioVigente,
            dadosDeModalidade ?? DadosDeModalidadeDeTeste.DoCatalogo,
            tiposDeAtoUnicos ?? TiposDeAtoUnicosDeTeste.Nenhum,
            corretores ?? CorretoresDeTeste.SemConsolidacao,
            protecao ?? SemProtecaoVigente,
            motivosEscolhidos ?? SemMotivosEscolhidos,
            HistoricoDasVersoesPublicadas.Lido(dadosDasVersoesPublicadas))
        { DadosDoCandidato = DadosDeModalidadeDeTeste.Citados, MunicipiosDoGeo = MunicipiosConferidosNoGeo.Nenhum, Precedencias = PrecedenciasDosCadastros.Lidas([]), CatalogoDosDados = ComOsDerivadosDoSistema, DadosParaOpcoes = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal) { ["EDICOES_DO_ENEM"] = new(true, true, [], "Nome do dado"), ["DADO_OPCAO_DE_TESTE"] = new(true, false, [], "Nome do dado") } };
}
