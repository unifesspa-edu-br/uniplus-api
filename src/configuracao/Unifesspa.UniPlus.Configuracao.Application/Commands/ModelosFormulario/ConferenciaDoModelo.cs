namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;

using System.Text.Json;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O catálogo de dados na forma em que o modelo é conferido: os dados, o vocabulário dos
/// predicados, o domínio dos categóricos que o catálogo não enumera, as dependências dos derivados
/// por regra e o formato dos dados de texto.
/// </summary>
internal sealed record CatalogoDoModelo(
    IReadOnlyDictionary<string, DadoDoCatalogo> Dados,
    IReadOnlyDictionary<string, DescritorDadoCandidato> Vocabulario,
    IReadOnlyDictionary<string, DominioDeValores> DominiosDinamicos,
    IReadOnlyDictionary<string, IReadOnlyCollection<string>> Derivacoes,
    IReadOnlyDictionary<string, string> Formatos)
{
    public static CatalogoDoModelo De(IReadOnlyList<DadoCandidato> dados) => new(
        VocabularioDoCatalogo.ParaRegras(dados),
        VocabularioDoCatalogo.DescritoresDoFormulario(dados),
        VocabularioDoCatalogo.DominiosDinamicos(dados),
        VocabularioDoCatalogo.Derivacoes(dados),
        VocabularioDoCatalogo.Formatos(dados));
}

/// <summary>O que o modelo gravado já vincula no catálogo: o vínculo existente não é recusado ao ser desativado.</summary>
internal sealed record VinculosDoModelo(VinculosDeDados Dados, IReadOnlySet<(Guid TermoId, Guid VersaoId)> Termos)
{
    public static VinculosDoModelo Nenhum { get; } = new(
        new VinculosDeDados(new HashSet<string>(), new HashSet<(string, string)>()), new HashSet<(Guid, Guid)>());
}

/// <summary>
/// A conferência do conteúdo do modelo contra o catálogo, pelas mesmas regras do formulário do
/// processo (<see cref="ConferenciaNoCatalogo"/>, <see cref="CoerenciaDoCampo"/>,
/// <see cref="PredicadoDnfValidador"/>). Cobre o dado que cada item e cada campo de grupo coleta, o tipo do campo, as
/// regras, as restrições, os pressupostos, a versão dos termos e o vínculo novo a dado ou valor
/// desativado. O item de forma inválida não é conferido: a recusa dele é a de forma, do modelo.
/// </summary>
/// <remarks>
/// Os valores das fontes do processo — opções declaradas, modalidades e municípios do FADA — só
/// existem no processo. Aqui são aceitos pela forma, e a cópia do modelo no processo os confere de
/// novo.
/// </remarks>
internal static class ConferenciaDoModelo
{
    public static List<FieldError> Conferir(
        ConteudoLido conteudo,
        CatalogoDoModelo catalogo,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes,
        VinculosDoModelo existentes)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(versoes);
        ArgumentNullException.ThrowIfNull(existentes);
        return [
            .. ConferirItens(conteudo, catalogo),
            .. ConferirGrupos(conteudo, catalogo),
            .. ConferirDocumentos(conteudo.Documentos.ComCaminhoNaOrdemDoPedido(), catalogo),
            .. ConferirPaginas(conteudo.Paginas, catalogo),
            .. ConferirTermos(conteudo.Termos, catalogo, versoes, existentes.Termos),
            .. ConferirPressupostos(conteudo.Pressupostos, catalogo),
            .. ConferirVinculos(conteudo, catalogo, existentes),
        ];
    }

    /// <summary>O que o modelo gravado já vincula: os dados e valores, e a versão de cada termo.</summary>
    public static VinculosDoModelo VinculosGravados(ConteudoDoModelo conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return new(Vinculos(conteudo), conteudo.Termos.Select(static t => (t.TermoId, t.VersaoId)).ToHashSet());
    }

    /// <summary>
    /// O que o conteúdo vincula no catálogo: os dados dos campos — itens e campos de grupo — e dos
    /// pressupostos, os dados e valores citados pelas regras, os dados cujas respostas formam opções
    /// e os valores das opções permitidas de cada campo.
    /// </summary>
    public static VinculosDeDados Vinculos(ConteudoDoModelo conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        ItemDoModelo[] campos = [.. conteudo.Campos()];
        IEnumerable<(string Dado, JsonElement Valor)> condicoes = conteudo.CondicoesDasRegras().Select(static c => (c.Dado, c.Valor));
        IEnumerable<(string Dado, string Valor)> opcoes = campos.SelectMany(static i => i.ValoresPermitidos());
        IEnumerable<string> dados = campos.Select(static i => i.DadoCodigo)
            .Concat(conteudo.Pressupostos)
            .Concat(campos.SelectMany(static i => i.Regras.Restricoes.SelectMany(static r => r.DadosCitados)))
            .Concat(conteudo.Documentos.ComCaminho().Select(static c => c.Documento.PorOpcao?.DadoCodigo).OfType<string>());
        return VinculosDeDados.De(dados, condicoes, opcoes);
    }

    /// <summary>Os itens lidos e, dos itens que a leitura recusou, o dado que coletam, cada um na posição do pedido.</summary>
    private static IEnumerable<FieldError> ConferirItens(ConteudoLido conteudo, CatalogoDoModelo catalogo) =>
        conteudo.Itens.Select(item => (Lugar: new LugarDoCampo(item.Indice),
                Recusas: ConferirCampo(item.Item, $"itens[{item.Indice}]", catalogo, ConferenciaNoCatalogo.DadoDoItem)))
            .Concat(conteudo.PartesNaoLidas.Campos.Where(static campo => !campo.DeGrupo).Select(campo =>
                (campo.Lugar, Recusas: ConferirDadoDoCampoNaoLido(campo, catalogo, ConferenciaNoCatalogo.DadoDoItem))))
            .OrderBy(static parte => parte.Lugar.Posicao)
            .SelectMany(static parte => parte.Recusas);

    /// <summary>
    /// Os grupos lidos e, dos grupos que a leitura recusou, os campos que ela aceitou e o dado dos que recusou, cada um na
    /// posição do grupo no pedido e, dentro do grupo, na do campo.
    /// </summary>
    private static IEnumerable<FieldError> ConferirGrupos(ConteudoLido conteudo, CatalogoDoModelo catalogo) =>
        conteudo.Grupos.Lidos.Select(grupo => (Lugar: new LugarDoCampo(grupo.Indice, 0),
                Recusas: ConferirGrupo(grupo.Grupo, $"grupos[{grupo.Indice}]", catalogo)))
            .Concat(conteudo.Grupos.CamposDeGruposNaoLidos.Select(campo => (Lugar: new LugarDoCampo(campo.Grupo, campo.Posicao),
                Recusas: ConferirCampo(campo.Campo, campo.Caminho, catalogo, ConferenciaNoCatalogo.DadoDoSubitem))))
            .Concat(conteudo.PartesNaoLidas.Campos.Where(static campo => campo.DeGrupo).Select(campo =>
                (campo.Lugar, Recusas: ConferirDadoDoCampoNaoLido(campo, catalogo, ConferenciaNoCatalogo.DadoDoSubitem))))
            .OrderBy(static parte => parte.Lugar.Posicao).ThenBy(static parte => parte.Lugar.NoGrupo)
            .SelectMany(static parte => parte.Recusas);

    private static IEnumerable<FieldError> ConferirDadoDoCampoNaoLido(
        CampoNaoLido campo,
        CatalogoDoModelo catalogo,
        Func<string, IReadOnlyDictionary<string, DadoDoCatalogo>, DomainError?> recusaDeColetavel) =>
        recusaDeColetavel(campo.DadoCodigo, catalogo.Dados) is { } recusa
            ? [new FieldError($"{campo.Caminho}.dadoCodigo", recusa, campo.DadoCodigo)]
            : [];

    private static IEnumerable<FieldError> ConferirGrupo(GrupoDoModelo grupo, string caminho, CatalogoDoModelo catalogo) =>
    [
        .. ConferirPredicados(caminho, grupo.Predicados(), catalogo),
        .. grupo.Subitens.SelectMany((subitem, posicao) =>
            ConferirCampo(subitem, $"{caminho}.subitens[{posicao}]", catalogo, ConferenciaNoCatalogo.DadoDoSubitem)),
    ];

    private static IEnumerable<FieldError> ConferirDocumentos(
        IEnumerable<(string Caminho, DocumentoExigidoDoModelo Documento)> documentos, CatalogoDoModelo catalogo) =>
        documentos.SelectMany(documento => ConferirDocumento(documento.Documento, documento.Caminho, catalogo));

    private static IEnumerable<FieldError> ConferirDocumento(DocumentoExigidoDoModelo documento, string caminho, CatalogoDoModelo catalogo) =>
    [
        .. ConferirPredicados(caminho, documento.Predicados(), catalogo),
        .. ConferirExigenciaPorOpcao(documento.PorOpcao, caminho, catalogo),
    ];

    private static IEnumerable<FieldError> ConferirPaginas(IReadOnlyList<(int Indice, PaginaDoModelo Pagina)> paginas, CatalogoDoModelo catalogo) =>
        paginas.SelectMany(pagina => ConferirPredicados($"paginas[{pagina.Indice}]", pagina.Pagina.Predicados(), catalogo));

    private static IEnumerable<FieldError> ConferirTermos(
        IReadOnlyList<(int Indice, TermoDoModelo Termo)> termos,
        CatalogoDoModelo catalogo,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes,
        IReadOnlySet<(Guid TermoId, Guid VersaoId)> termosExistentes) =>
        termos.SelectMany(termo => ConferirTermo(termo.Termo, $"termos[{termo.Indice}]", catalogo, versoes, termosExistentes));

    private static IEnumerable<FieldError> ConferirTermo(
        TermoDoModelo termo,
        string caminho,
        CatalogoDoModelo catalogo,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes,
        IReadOnlySet<(Guid TermoId, Guid VersaoId)> termosExistentes) =>
    [
        .. ConferirPredicados(caminho, termo.Predicados(), catalogo),
        .. ConferirVersaoDoTermo(termo, caminho, versoes, termosExistentes),
    ];

    private static IEnumerable<FieldError> ConferirPressupostos(IReadOnlyList<string> pressupostos, CatalogoDoModelo catalogo) =>
        pressupostos.SelectMany((pressuposto, posicao) => ConferirPressuposto(pressuposto, $"pressupostos[{posicao}]", catalogo));

    private static IEnumerable<FieldError> ConferirPressuposto(string pressuposto, string caminho, CatalogoDoModelo catalogo)
    {
        string codigo = pressuposto;
        return CodigoDadoCandidato.EhValido(pressuposto) && ConferenciaNoCatalogo.DadoDoItem(codigo, catalogo.Dados) is { } recusa
            ? [new FieldError(caminho, recusa, codigo)]
            : [];
    }

    private static IEnumerable<FieldError> ConferirVinculos(ConteudoLido conteudo, CatalogoDoModelo catalogo, VinculosDoModelo existentes)
    {
        VinculosDeDados propostos = VinculosDeDados.Unir([Vinculos(conteudo.ParaConteudo().NaFormaGravada()), VinculosDasPartesNaoLidas.De(conteudo)]);
        return ConferenciaNoCatalogo.VinculoNovo(catalogo.Dados, existentes.Dados, propostos) is { IsFailure: true } vinculo ? vinculo.Errors : [];
    }

    /// <summary>
    /// O campo do modelo contra o catálogo: o dado coletável — como item ou como campo de grupo,
    /// conforme <paramref name="recusaDeColetavel"/> —, o tipo do campo, as regras e as restrições.
    /// O campo de forma inválida não é conferido: a recusa dele é a de forma, do modelo.
    /// </summary>
    private static IEnumerable<FieldError> ConferirCampo(
        ItemDoModelo item,
        string caminho,
        CatalogoDoModelo catalogo,
        Func<string, IReadOnlyDictionary<string, DadoDoCatalogo>, DomainError?> recusaDeColetavel)
    {
        if (FormaDoItem.ValidarFormaBasica(item.DadoCodigo, item.Ordem, item.Apresentacao.Rotulo).Count > 0)
        {
            return [];
        }

        string codigo = item.DadoCodigo;
        return recusaDeColetavel(codigo, catalogo.Dados) is { } naoColetavel
            ? [new FieldError($"{caminho}.dadoCodigo", naoColetavel, codigo)]
            : ConferirCampoDeDadoColetavel(item, codigo, caminho, catalogo);
    }

    private static IEnumerable<FieldError> ConferirCampoDeDadoColetavel(ItemDoModelo item, string codigo, string caminho, CatalogoDoModelo catalogo)
    {
        DadoDoCatalogo dado = catalogo.Dados[codigo];
        return
        [
            .. ConferirTipoDoCampo(item, dado, codigo, caminho),
            .. ConferirPredicados(caminho, item.Predicados(), catalogo),
            .. ConferenciaNoCatalogo.SemanticaDasRestricoes(
                dado, item.Apresentacao.TipoDeCampo, item.Regras.Restricoes, catalogo.Dados, catalogo.Vocabulario, catalogo.DominiosDinamicos)
                .Select(restricao => restricao.NoCaminhoDe($"{caminho}.{DadoColetadoInput.CaminhoDasRegras}")),
            .. ConferirImpedimentoDoItem(item, caminho, catalogo),
        ];
    }

    private static IEnumerable<FieldError> ConferirImpedimentoDoItem(ItemDoModelo item, string caminho, CatalogoDoModelo catalogo) =>
        ConferirPredicado($"{caminho}.{DadoColetadoInput.CaminhoDasRegras}.impedimento.quando", item.Regras.Impedimento?.Quando, catalogo) is { } recusa ? [recusa] : [];

    private static IEnumerable<FieldError> ConferirTipoDoCampo(ItemDoModelo item, DadoDoCatalogo dado, string codigo, string caminho) =>
        CoerenciaDoCampo.Validar(codigo, item.Apresentacao.TipoDeCampo, dado.Dominio, dado.Cardinalidade, dado.FonteValores) is { } incoerencia
            ? [new FieldError($"{caminho}.{DadoColetadoInput.CaminhoDaApresentacao}.tipoDeCampo", incoerencia, codigo)]
            : [];

    private static IEnumerable<FieldError> ConferirVersaoDoTermo(
        TermoDoModelo termo,
        string caminho,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes,
        IReadOnlySet<(Guid TermoId, Guid VersaoId)> termosExistentes)
    {
        // A versão já escolhida pelo modelo continua com ele, mesmo que o catálogo tenha excluído o
        // termo depois: a recusa é só do vínculo novo (ADR-0136).
        if (termosExistentes.Contains((termo.TermoId, termo.VersaoId))
            || (versoes.TryGetValue(termo.VersaoId, out VersaoTermoConsentimentoView? versao) && versao.TermoId == termo.TermoId))
        {
            return [];
        }

        return [new FieldError($"{caminho}.{TermoExigidoInput.CaminhoDoTermo}.versaoId", new DomainError(
            ModeloFormularioErrorCodes.TermoVersaoNaoEncontrada,
            "A versão informada não existe no catálogo de termos, ou pertence a outro termo."),
            $"{termo.TermoId}/{termo.VersaoId}")];
    }

    private static IEnumerable<FieldError> ConferirPredicados(
        string caminhoDaParte, IEnumerable<PredicadoNaEntrada> predicados, CatalogoDoModelo catalogo) =>
        predicados
            .Select(predicado => ConferirPredicado($"{caminhoDaParte}.{predicado.Caminho}", predicado.Predicado, catalogo))
            .OfType<FieldError>();

    /// <summary>
    /// A regra que cita dado calculado de atributos do candidato é recusada antes da semântica; a
    /// citação de dado fora do formulário é do grafo do modelo. A recusa leva o dado (e o valor, quando
    /// é do valor) que a causa.
    /// </summary>
    private static FieldError? ConferirPredicado(string campo, PredicadoDnf? predicado, CatalogoDoModelo catalogo)
    {
        if (predicado is null)
        {
            return null;
        }

        if (ConferenciaNoCatalogo.AtributoCitado(predicado.DadosCitados, catalogo.Dados) is { } atributo)
        {
            return new(campo, ConferenciaNoCatalogo.CitacaoDeAtributoDoCandidato([atributo], catalogo.Dados)!, atributo);
        }

        return PredicadoDnfValidador.ValidarComCausa(predicado, catalogo.Vocabulario, null, catalogo.DominiosDinamicos)
            is ({ IsFailure: true } recusa, { } causa, _)
            ? new(campo, recusa.Error!, causa)
            : null;
    }

    private static IEnumerable<FieldError> ConferirExigenciaPorOpcao(ExigenciaPorOpcao? porOpcao, string caminho, CatalogoDoModelo catalogo) =>
        porOpcao is not null && CodigoDadoCandidato.EhValido(porOpcao.DadoCodigo) && RecusaDoDadoPorOpcao(porOpcao.DadoCodigo, catalogo) is { } recusa
            ? [new FieldError($"{caminho}.porOpcao.dadoCodigo", recusa, porOpcao.DadoCodigo)]
            : [];

    /// <summary>
    /// O documento só se multiplica pelas opções que o processo declara para o dado: são elas que a
    /// aplicação do modelo enumera. Dado de valores globais ou de outra fonte não tem essa lista.
    /// </summary>
    private static DomainError? RecusaDoDadoPorOpcao(string dadoCodigoInformado, CatalogoDoModelo catalogo)
    {
        string dadoCodigo = dadoCodigoInformado;
        if (!catalogo.Dados.TryGetValue(dadoCodigo, out DadoDoCatalogo? dado))
        {
            return ConferenciaNoCatalogo.DadoDesconhecido();
        }

        return dado.Dominio == TipoDoDado.Opcao
            && dado.FonteValores == FonteValoresDado.OpcoesDoProcesso
            ? null
            : new(ModeloFormularioErrorCodes.ExigenciaPorOpcaoInvalida,
                "O documento só pode ser exigido uma vez por opção de dado cujas opções o processo declara. Informe um dado que atenda a essa condição.");
    }
}
