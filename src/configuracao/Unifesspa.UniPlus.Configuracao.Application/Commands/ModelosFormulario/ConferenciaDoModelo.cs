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
    DadosCalculadosDoCatalogo Calculados,
    IReadOnlyDictionary<string, string> Formatos)
{
    public ListasVaziasJaGravadas ListasVazias { get; init; } = ListasVaziasJaGravadas.Nenhuma;

    public static CatalogoDoModelo De(IReadOnlyList<DadoCandidato> dados) => new(
        VocabularioDoCatalogo.ParaRegras(dados),
        VocabularioDoCatalogo.DescritoresDoFormulario(dados),
        VocabularioDoCatalogo.DominiosDinamicos(dados),
        DadosCalculadosDoCatalogo.De(dados),
        VocabularioDoCatalogo.Formatos(dados));
}

/// <summary>O que o modelo gravado já vincula no catálogo: o vínculo existente não é recusado ao ser desativado.</summary>
internal sealed record VinculosDoModelo(VinculosDeDados Dados, IReadOnlySet<(Guid TermoId, Guid VersaoId)> Termos)
{
    public ListasVaziasJaGravadas ListasVazias { get; init; } = ListasVaziasJaGravadas.Nenhuma;

    public static VinculosDoModelo Nenhum { get; } = new(
        new VinculosDeDados(new HashSet<string>(), new HashSet<(string, string)>()), new HashSet<(Guid, Guid)>());
}

/// <summary>
/// A conferência do conteúdo do modelo contra o catálogo, pelas mesmas regras do formulário do
/// processo (<see cref="ConferenciaNoCatalogo"/>, <see cref="CoerenciaDoCampo"/>,
/// <see cref="PredicadoDnfValidador"/>). Cobre o dado que cada item e cada campo de grupo coleta, o tipo do campo, as
/// regras, as restrições, os pressupostos, a versão dos termos e o vínculo novo a dado ou valor
/// desativado. As condições são conferidas também quando a forma do campo é recusada.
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
        catalogo = catalogo with { ListasVazias = existentes.ListasVazias };
        return [
            .. ConferirItens(conteudo, catalogo),
            .. ConferirGrupos(conteudo, catalogo),
            .. ConferirDocumentos(conteudo, catalogo),
            .. ConferirPaginas(conteudo, catalogo),
            .. ConferirTermos(conteudo, catalogo, versoes, existentes.Termos),
            .. ConferirPressupostos(conteudo.Pressupostos, catalogo),
            .. ConferirVinculos(conteudo, catalogo, existentes),
        ];
    }

    /// <summary>O que o modelo gravado já vincula: os dados e valores, e a versão de cada termo.</summary>
    public static VinculosDoModelo VinculosGravados(ConteudoDoModelo conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        return new(Vinculos(conteudo), conteudo.Termos.Select(static t => (t.TermoId, t.VersaoId)).ToHashSet())
        { ListasVazias = ListasVaziasJaGravadas.De(conteudo.CondicoesDasRegras()) };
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
                Recusas: ConferirCampo(item.Item.DadoCodigo, item.Item.Apresentacao.TipoDeCampo, RegrasLidasDoCampo.De(item.Item.Regras), $"itens[{item.Indice}]", catalogo, ConferenciaNoCatalogo.DadoDoItem)))
            .Concat(conteudo.PartesNaoLidas.Campos.Where(static campo => !campo.DeGrupo).Select(campo =>
                (campo.Lugar, Recusas: ConferirCampo(campo.DadoCodigo, campo.Tipo, campo.Regras, campo.Caminho, catalogo, ConferenciaNoCatalogo.DadoDoItem))))
            .OrderBy(static parte => parte.Lugar.Posicao)
            .SelectMany(static parte => parte.Recusas);

    /// <summary>
    /// Os grupos lidos e, dos grupos que a leitura recusou, os campos que ela aceitou e o dado dos que recusou, cada um na
    /// posição do grupo no pedido e, dentro do grupo, na do campo.
    /// </summary>
    private static IEnumerable<FieldError> ConferirGrupos(ConteudoLido conteudo, CatalogoDoModelo catalogo) =>
        conteudo.Grupos.Lidos.Select(grupo => (Lugar: new LugarDoCampo(grupo.Indice, 0),
                Recusas: ConferirGrupo(grupo.Grupo, $"grupos[{grupo.Indice}]", catalogo)))
            .Concat(conteudo.PartesNaoLidas.Grupos.Select(grupo => (Lugar: new LugarDoCampo(grupo.Posicao),
                Recusas: ConferirPredicados($"grupos[{grupo.Posicao}]", grupo.Predicados, catalogo))))
            .Concat(conteudo.Grupos.CamposDeGruposNaoLidos.Select(campo => (Lugar: new LugarDoCampo(campo.Grupo, campo.Posicao),
                Recusas: ConferirCampo(campo.Campo.DadoCodigo, campo.Campo.Apresentacao.TipoDeCampo, RegrasLidasDoCampo.De(campo.Campo.Regras), campo.Caminho, catalogo, ConferenciaNoCatalogo.DadoDoSubitem))))
            .Concat(conteudo.PartesNaoLidas.Campos.Where(static campo => campo.DeGrupo).Select(campo =>
                (campo.Lugar, Recusas: ConferirCampo(campo.DadoCodigo, campo.Tipo, campo.Regras, campo.Caminho, catalogo, ConferenciaNoCatalogo.DadoDoSubitem))))
            .OrderBy(static parte => parte.Lugar.Posicao).ThenBy(static parte => parte.Lugar.NoGrupo)
            .SelectMany(static parte => parte.Recusas);

    private static IEnumerable<FieldError> ConferirGrupo(GrupoDoModelo grupo, string caminho, CatalogoDoModelo catalogo) =>
    [
        .. ConferirPredicados(caminho, grupo.Predicados(), catalogo),
        .. grupo.Subitens.SelectMany((subitem, posicao) =>
            ConferirCampo(subitem.DadoCodigo, subitem.Apresentacao.TipoDeCampo, RegrasLidasDoCampo.De(subitem.Regras), $"{caminho}.subitens[{posicao}]", catalogo, ConferenciaNoCatalogo.DadoDoSubitem)),
    ];

    private static IEnumerable<FieldError> ConferirDocumentos(ConteudoLido conteudo, CatalogoDoModelo catalogo) =>
        conteudo.Documentos.ComLugarNaOrdemDoPedido()
            .Select(static d => new DocumentoParaConferencia(d.Lugar, d.Documento.Predicados(), d.Documento.PorOpcao?.DadoCodigo))
            .Concat(conteudo.PartesNaoLidas.Documentos).OrderBy(static d => d.Lugar.Ordem)
            .SelectMany(d => ConferirDocumento(d, catalogo));

    private static IEnumerable<FieldError> ConferirDocumento(DocumentoParaConferencia documento, CatalogoDoModelo catalogo) =>
    [
        .. ConferirPredicados(documento.Lugar.Caminho, documento.Predicados, catalogo),
        .. ConferirExigenciaPorOpcao(documento.DadoPorOpcao, documento.Lugar.Caminho, catalogo),
    ];

    private static IEnumerable<FieldError> ConferirPaginas(ConteudoLido conteudo, CatalogoDoModelo catalogo) =>
        conteudo.Paginas.Select(static p => new ParteParaConferencia(p.Indice, p.Pagina.Predicados()))
            .Concat(conteudo.PartesNaoLidas.Paginas).OrderBy(static p => p.Posicao)
            .SelectMany(p => ConferirPredicados($"paginas[{p.Posicao}]", p.Predicados, catalogo));

    private static IEnumerable<FieldError> ConferirTermos(
        ConteudoLido conteudo, CatalogoDoModelo catalogo,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes,
        IReadOnlySet<(Guid TermoId, Guid VersaoId)> termosExistentes) =>
        conteudo.TermosParaConferencia().SelectMany(termo => ConferirTermo(termo, $"termos[{termo.Posicao}]", catalogo, versoes, termosExistentes));

    private static IEnumerable<FieldError> ConferirTermo(
        TermoParaConferencia termo, string caminho, CatalogoDoModelo catalogo,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes,
        IReadOnlySet<(Guid TermoId, Guid VersaoId)> termosExistentes) =>
    [
        .. ConferirPredicados(caminho, termo.Predicados, catalogo),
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

    private static IEnumerable<FieldError> ConferirCampo(
        string? codigo, TipoDeCampo? tipo, RegrasLidasDoCampo regras, string caminho, CatalogoDoModelo catalogo,
        Func<string, IReadOnlyDictionary<string, DadoDoCatalogo>, DomainError?> recusaDeColetavel)
    {
        DomainError? recusa = FormaDoItem.CodigoDoDadoTemFormaAceita(codigo) ? recusaDeColetavel(codigo!, catalogo.Dados) : null;
        DadoDoCatalogo? dado = recusa is null && codigo is not null ? catalogo.Dados.GetValueOrDefault(codigo) : null;
        DomainError? incoerencia = dado is not null && tipo is { } campo
            ? CoerenciaDoCampo.Validar(codigo!, campo, dado.Dominio, dado.Cardinalidade, dado.FonteValores) : null;
        return
        [
            .. recusa is null ? [] : new[] { new FieldError($"{caminho}.dadoCodigo", recusa, codigo) },
            .. incoerencia is null ? [] : new[] { new FieldError($"{caminho}.apresentacao.tipoDeCampo", incoerencia, codigo) },
            .. ConferirRegrasDoCampo(regras, incoerencia is null ? dado : null, tipo, caminho, catalogo),
        ];
    }

    private static IEnumerable<FieldError> ConferirRegrasDoCampo(
        RegrasLidasDoCampo regras, DadoDoCatalogo? dado, TipoDeCampo? tipo, string caminho, CatalogoDoModelo catalogo)
    {
        string prefixo = $"{caminho}.{DadoColetadoInput.CaminhoDasRegras}";
        return
        [
            .. ConferirPredicado($"{prefixo}.exibicao", regras.Exibicao, catalogo),
            .. ConferirPredicado($"{prefixo}.obrigatoriedade.predicado", regras.PredicadoDaObrigatoriedadeParaConferencia, catalogo),
            .. ConferenciaNoCatalogo.SemanticaDasRestricoes(dado, tipo, regras, catalogo.Dados, catalogo.Vocabulario, catalogo.DominiosDinamicos, catalogo.ListasVazias)
                .Select(restricao => restricao.NoCaminhoDe(prefixo)),
            .. ConferirPredicado($"{prefixo}.impedimento.quando", regras.QuandoDoImpedimentoParaConferencia, catalogo),
        ];
    }

    private static IEnumerable<FieldError> ConferirVersaoDoTermo(
        TermoParaConferencia termo,
        string caminho,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes,
        IReadOnlySet<(Guid TermoId, Guid VersaoId)> termosExistentes)
    {
        // A versão já escolhida pelo modelo continua com ele, mesmo que o catálogo tenha excluído o
        // termo depois: a recusa é só do vínculo novo (ADR-0136).
        if (termo is not { TermoId: { } termoId, VersaoId: { } versaoId }
            || termosExistentes.Contains((termoId, versaoId))
            || (versoes.TryGetValue(versaoId, out VersaoTermoConsentimentoView? versao) && versao.TermoId == termoId))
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
        predicados.SelectMany(predicado => ConferirPredicado($"{caminhoDaParte}.{predicado.Caminho}", predicado.Predicado, catalogo));

    private static IEnumerable<FieldError> ConferirPredicado(string campo, PredicadoDnf? predicado, CatalogoDoModelo catalogo) =>
        predicado is null ? [] : PredicadoDnfValidador.Validar(predicado, catalogo.Vocabulario, null, catalogo.DominiosDinamicos, catalogo.ListasVazias)
            .Errors.Select(recusa => recusa.NoCaminhoDe(campo));

    private static IEnumerable<FieldError> ConferirExigenciaPorOpcao(string? dadoCodigo, string caminho, CatalogoDoModelo catalogo) =>
        CodigoDadoCandidato.EhValido(dadoCodigo) && RecusaDoDadoPorOpcao(dadoCodigo!, catalogo) is { } recusa
            ? [new FieldError($"{caminho}.porOpcao.dadoCodigo", recusa, dadoCodigo)]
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
