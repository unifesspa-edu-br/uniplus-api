namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Um valor do domínio de um dado no catálogo; o desativado não aceita vínculo novo.</summary>
/// <param name="Nome">O nome da opção como o catálogo a descreve, o que as recusas mostram no lugar do código; ausente quando o catálogo não a descreve.</param>
public sealed record ValorDoCatalogo(string Codigo, string? Nome, bool Ativo);

/// <summary>Os vínculos que um campo do pedido cita, para a recusa apontar o campo; sem campo, a recusa não o aponta.</summary>
public sealed record VinculosDoCampo(string? Campo, VinculosDeDados Vinculos);

/// <summary>
/// O dado do catálogo como as regras do formulário o conferem, pelos tokens do catálogo. O processo
/// o lê pelo contrato da Configuração, e o modelo, pela própria entidade.
/// </summary>
/// <param name="Nome">O nome legível do dado no catálogo, o que as recusas mostram no lugar do código.</param>
/// <param name="Valores">Os valores de um categórico de fonte global; vazio nos demais.</param>
/// <param name="ProtecaoAprovada">Se a proteção de dados aprovou a proteção do dado; sem a aprovação, o dado não aceita vínculo novo.</param>
public sealed record DadoDoCatalogo(
    string Codigo,
    string Nome,
    TipoDoDado Dominio,
    QuantidadeDeValores Cardinalidade,
    OrigemDado Origem,
    string Binding,
    FonteValoresDado? FonteValores,
    EscopoDado Escopo,
    bool Ativo,
    IReadOnlyList<ValorDoCatalogo> Valores,
    bool ProtecaoAprovada)
{
    public const int CodigoMaxLength = 50;
}

/// <summary>
/// A conferência das regras do formulário contra o catálogo de dados, no processo e no modelo: o
/// dado que o item coleta, os dados que as regras citam, as restrições de valor e o vínculo novo a
/// dado ou valor desativado.
/// </summary>
public static class ConferenciaNoCatalogo
{
    /// <summary>
    /// Coletável é o dado declarado, respondido num campo de formulário, do próprio candidato. O
    /// derivado e o calculado não se respondem; o de membro de grupo só existe dentro do grupo.
    /// </summary>
    public static bool EhColetavel(DadoDoCatalogo dado) => EhRespondidoNoEscopo(dado, EscopoDado.Candidato);

    /// <summary>
    /// Coletável num campo de grupo repetível é o dado declarado, respondido num campo de formulário,
    /// de membro do grupo: cada ocorrência responde o seu.
    /// </summary>
    public static bool EhColetavelEmGrupo(DadoDoCatalogo dado) => EhRespondidoNoEscopo(dado, EscopoDado.MembroGrupo);

    /// <summary>O dado que o campo do grupo coleta: existe no catálogo e é coletável em grupo.</summary>
    public static DomainError? DadoDoSubitem(string dadoCodigo, IReadOnlyDictionary<string, DadoDoCatalogo> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        if (!catalogo.TryGetValue(dadoCodigo, out DadoDoCatalogo? dado))
        {
            return DadoDesconhecido();
        }

        return EhColetavelEmGrupo(dado)
            ? null
            : new DomainError(
                ItemFormularioErrorCodes.DadoNaoColetavel,
                $"O dado do candidato '{dado.Nome}' não é coletável num campo do grupo: só o dado declarado de membro de grupo é respondido "
                + "em cada ocorrência — dados do próprio candidato, derivados e calculados não.");
    }

    private static bool EhRespondidoNoEscopo(DadoDoCatalogo dado, EscopoDado escopo)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return dado.Origem == OrigemDado.Declarado
            && dado.Escopo == escopo
            && VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.CampoFormulario);
    }

    /// <summary>A recusa do dado do candidato que o catálogo não tem; o código informado não é repetido, pois a recusa já aponta o campo.</summary>
    public static DomainError DadoDesconhecido() =>
        new(ItemFormularioErrorCodes.DadoDesconhecido, "O dado do candidato informado não existe no catálogo.");

    /// <summary>O dado que o item coleta: existe no catálogo e é coletável.</summary>
    public static DomainError? DadoDoItem(string dadoCodigo, IReadOnlyDictionary<string, DadoDoCatalogo> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        if (!catalogo.TryGetValue(dadoCodigo, out DadoDoCatalogo? dado))
        {
            return DadoDesconhecido();
        }

        return EhColetavel(dado)
            ? null
            : new DomainError(
                ItemFormularioErrorCodes.DadoNaoColetavel,
                $"O dado do candidato '{dado.Nome}' não é coletável num campo: só o dado declarado do próprio candidato é respondido no "
                + "formulário — dados derivados, calculados e de membro de grupo não.");
    }

    /// <summary>
    /// A recusa de citar, numa regra do formulário, um dado que o sistema calcula de atributos do
    /// candidato sem dependências declaradas (<see cref="DerivadosDoSistema"/>), como a renda per
    /// capita: o formulário não tem como saber em que ponto ele fica conhecido. O que declara as
    /// dependências é conferido pelo grafo do formulário, como o derivado por regra.
    /// </summary>
    public static DomainError? CitacaoDeAtributoDoCandidato(IEnumerable<string> citados, IReadOnlyDictionary<string, DadoDoCatalogo> catalogo) =>
        AtributoCitado(citados, catalogo) is { } atributo
            ? new DomainError(
                GrafoFormularioErrorCodes.CitaAtributoDoCandidato,
                $"O dado '{atributo}' é calculado pelo sistema a partir de atributos do candidato sem dependências declaradas e não pode ser citado em regra do formulário.")
            : null;

    /// <summary>O primeiro dado citado que é atributo do candidato sem dependências declaradas.</summary>
    public static string? AtributoCitado(IEnumerable<string> citados, IReadOnlyDictionary<string, DadoDoCatalogo> catalogo)
    {
        ArgumentNullException.ThrowIfNull(citados);
        ArgumentNullException.ThrowIfNull(catalogo);
        return citados.FirstOrDefault(c => c is not null && catalogo.TryGetValue(c, out DadoDoCatalogo? dado)
            && VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.AtributoCandidato)
            && !DerivadosDoSistema.Dependencias.ContainsKey(c));
    }

    /// <summary>
    /// As restrições contra o catálogo: a condição de cada grupo de opções valida como qualquer
    /// predicado; os valores permitidos são do domínio do próprio dado, conferidos como a condição
    /// <c>DADO ALGUM_DE [valores]</c>; e as respostas que formam as opções vêm de campos categóricos cujas
    /// opções são todas opções do campo, para que toda resposta anterior seja uma opção válida.
    /// A restrição que não cabe no tipo do campo fica para a recusa de coerência do item.
    /// </summary>
    public static IEnumerable<FieldError> SemanticaDasRestricoes(
        DadoDoCatalogo alvo,
        TipoDeCampo tipoDeCampo,
        IReadOnlyList<RestricaoValor> restricoes,
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario,
        IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos)
    {
        ArgumentNullException.ThrowIfNull(alvo);
        ArgumentNullException.ThrowIfNull(restricoes);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(vocabulario);
        ArgumentNullException.ThrowIfNull(dominiosDinamicos);
        return Semantica(alvo, tipoDeCampo, restricoes, catalogo, vocabulario, dominiosDinamicos);
    }

    /// <summary>
    /// Desativar um dado ou um valor no catálogo recusa só vínculo novo (ADR-0136): a configuração
    /// que já usava o dado, ou já citava o valor, continua com ele. O dado sem a proteção aprovada
    /// pela proteção de dados também só recusa vínculo novo (ADR-0153): quem já o vincula é barrado na
    /// publicação. Compara o que se propõe com o que já está vinculado e recusa, de uma vez, todo
    /// vínculo novo a desativado ou sem a aprovação.
    /// </summary>
    public static Result VinculoNovo(IReadOnlyDictionary<string, DadoDoCatalogo> catalogo, VinculosDeDados existentes, VinculosDeDados propostos)
    {
        ArgumentNullException.ThrowIfNull(propostos);

        IReadOnlyList<FieldError> erros = VinculosNovosNosCampos(catalogo, existentes, [new(null, propostos)]);
        return erros.Count > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    /// <summary>
    /// A mesma conferência do vínculo novo, com a recusa apontando o campo que cita o dado ou o valor: uma recusa por campo
    /// que cita, o mesmo dado citado em dois campos recusado nos dois. Saem primeiro os dados desativados, depois os sem
    /// a aprovação da proteção e por fim os valores desativados, cada tipo na ordem em que os campos citam.
    /// </summary>
    public static IReadOnlyList<FieldError> VinculosNovosNosCampos(
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo, VinculosDeDados existentes, IReadOnlyList<VinculosDoCampo> campos)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(existentes);
        ArgumentNullException.ThrowIfNull(campos);

        return
        [
            .. campos.SelectMany(campo => DadosDesativados(catalogo, existentes, campo)),
            .. campos.SelectMany(campo => DadosSemProtecao(catalogo, existentes, campo)),
            .. campos.SelectMany(campo => ValoresDesativados(catalogo, existentes, campo)),
        ];
    }

    private static IEnumerable<DadoDoCatalogo> DadosNovosNoCatalogo(
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo, VinculosDeDados existentes, VinculosDeDados propostos) =>
        propostos.Dados.Where(dado => !existentes.Dados.Contains(dado)).Order(StringComparer.Ordinal)
            .Select(dado => catalogo.GetValueOrDefault(dado)).OfType<DadoDoCatalogo>();

    private static IEnumerable<FieldError> DadosDesativados(
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo, VinculosDeDados existentes, VinculosDoCampo citacao) =>
        DadosNovosNoCatalogo(catalogo, existentes, citacao.Vinculos).Where(static dado => !dado.Ativo)
            .Select(dado => new FieldError(citacao.Campo, new DomainError(
                VinculoCatalogoErrorCodes.DadoDesativado,
                $"O dado do candidato '{dado.Nome}' está desativado no catálogo e não aceita vínculo novo."), dado.Codigo));

    private static IEnumerable<FieldError> DadosSemProtecao(
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo, VinculosDeDados existentes, VinculosDoCampo citacao) =>
        DadosNovosNoCatalogo(catalogo, existentes, citacao.Vinculos).Where(static dado => !dado.ProtecaoAprovada)
            .Select(dado => new FieldError(citacao.Campo, new DomainError(
                VinculoCatalogoErrorCodes.DadoComProtecaoPendente,
                $"O dado do candidato '{dado.Nome}' aguarda a aprovação do Representante do controlador e não pode ser incluído agora. "
                + "Retire o dado do formulário, da regra, da condição ou da exigência de documento em que ele foi incluído, "
                + "ou peça ao administrador do catálogo que envie a solicitação de aprovação, se ainda não a enviou."), dado.Codigo));

    private static IEnumerable<FieldError> ValoresDesativados(
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo, VinculosDeDados existentes, VinculosDoCampo citacao) =>
        citacao.Vinculos.Valores.Where(valor => !existentes.Valores.Contains(valor)
            && catalogo.TryGetValue(valor.Dado, out DadoDoCatalogo? f) && f.Valores.Any(v => v.Codigo == valor.Valor && !v.Ativo))
            .OrderBy(static v => v.Dado, StringComparer.Ordinal).ThenBy(static v => v.Valor, StringComparer.Ordinal)
            .Select(v => new FieldError(citacao.Campo, new DomainError(
                VinculoCatalogoErrorCodes.ValorDesativado, MensagemDoValorDesativado(catalogo[v.Dado], v.Valor)), $"{v.Dado}.{v.Valor}"));

    private static string MensagemDoValorDesativado(DadoDoCatalogo dado, string codigoDoValor) =>
        dado.Valores.First(v => v.Codigo == codigoDoValor).Nome is { } nome
            ? $"O valor '{nome}' do dado do candidato '{dado.Nome}' está desativado no catálogo e não aceita vínculo novo."
            : $"Um valor do dado do candidato '{dado.Nome}' está desativado no catálogo e não aceita vínculo novo.";

    private static IEnumerable<FieldError> Semantica(
        DadoDoCatalogo alvo,
        TipoDeCampo tipoDeCampo,
        IReadOnlyList<RestricaoValor> restricoes,
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario,
        IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos)
    {
        for (int indice = 0; indice < restricoes.Count; indice++)
        {
            if (!FormaDoItem.RestricaoCabeNoCampo(restricoes[indice].Tipo, tipoDeCampo))
            {
                continue;
            }

            foreach (FieldError erro in SemanticaDaRestricao(restricoes[indice], $"restricoes[{indice}]", alvo, catalogo, vocabulario, dominiosDinamicos))
            {
                yield return erro;
            }
        }
    }

    private static IEnumerable<FieldError> SemanticaDaRestricao(
        RestricaoValor restricao, string campo, DadoDoCatalogo alvo, IReadOnlyDictionary<string, DadoDoCatalogo> catalogo,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario, IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos)
    {
        if (restricao is OpcoesPermitidas opcoes)
        {
            return ConferirOpcoes(opcoes, campo, alvo, vocabulario, dominiosDinamicos);
        }

        return ConferirOutrasRestricoes(restricao, campo, alvo, catalogo, dominiosDinamicos) is { } erro ? [erro] : [];
    }

    private static FieldError? ConferirOutrasRestricoes(RestricaoValor restricao, string campo, DadoDoCatalogo alvo,
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo, IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos) =>
        restricao switch
        {
            OpcoesDasRespostas respostas when respostas.Dados.Any(f => !catalogo.TryGetValue(f, out DadoDoCatalogo? fonte) || !OpcoesDaFonteCabemNoAlvo(alvo, fonte, dominiosDinamicos)) =>
                RecusaDasRespostas(respostas, campo, alvo, catalogo, dominiosDinamicos),
            MunicipiosDaUf daUf when !catalogo.TryGetValue(daUf.DadoUf, out DadoDoCatalogo? uf)
                || uf.FonteValores != FonteValoresDado.UnidadesFederativas
                || uf.Cardinalidade != QuantidadeDeValores.ValorUnico =>
                new($"{campo}.dados", new DomainError(ItemFormularioErrorCodes.UfDoMunicipioInvalida,
                    "Os municípios da UF citam um campo de UF de resposta única, com as UFs do Geo."), daUf.DadoUf),
            _ => null,
        };

    private static FieldError RecusaDasRespostas(OpcoesDasRespostas respostas, string campo, DadoDoCatalogo alvo,
        IReadOnlyDictionary<string, DadoDoCatalogo> catalogo, IReadOnlyDictionary<string, DominioDeValores> dominios) =>
        new($"{campo}.dados", new DomainError(ItemFormularioErrorCodes.OpcoesDeOutroDominio,
            "As opções formadas pelas respostas vêm de campos de seleção cujas opções são todas opções do campo."),
            string.Join(',', respostas.Dados.Where(f => !catalogo.TryGetValue(f, out DadoDoCatalogo? fonte) || !OpcoesDaFonteCabemNoAlvo(alvo, fonte, dominios)).Order(StringComparer.Ordinal)));

    private static IEnumerable<FieldError> ConferirOpcoes(
        OpcoesPermitidas opcoes, string campo, DadoDoCatalogo alvo,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario, IReadOnlyDictionary<string, DominioDeValores> dominios)
    {
        for (int entrada = 0; entrada < opcoes.Entradas.Count; entrada++)
        {
            OpcoesCondicionadas grupo = opcoes.Entradas[entrada];
            if (grupo.Quando is { } quando
                && PredicadoDnfValidador.ValidarComCausa(quando, vocabulario, null, dominios) is ({ IsFailure: true } condicao, { } causa, _))
            {
                yield return new($"{campo}.entradas[{entrada}].quando", condicao.Error!, causa);
            }

            if (ConferirValores(grupo, campo, entrada, alvo, vocabulario, dominios) is { } erro)
            {
                yield return erro;
            }
        }
    }

    private static FieldError? ConferirValores(OpcoesCondicionadas grupo, string campo, int entrada, DadoDoCatalogo alvo,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario, IReadOnlyDictionary<string, DominioDeValores> dominios)
    {
        PredicadoDnf pertinencia = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(
            alvo.Codigo, Operador.AlgumDe, JsonSerializer.SerializeToElement(grupo.Valores.Order(StringComparer.Ordinal))).Value!)]).Value!;
        if (PredicadoDnfValidador.ValidarComCausa(pertinencia, vocabulario, null, dominios) is ({ IsFailure: true } valores, { } causaDosValores, _))
        {
            return new($"{campo}.entradas[{entrada}].valores", valores.Error!, causaDosValores);
        }
        return null;
    }

    /// <summary>
    /// Toda resposta possível da fonte é opção do alvo: os valores da fonte cabem nos do alvo; no
    /// domínio por formato, que não enumera valores, a fonte dos valores é a mesma.
    /// </summary>
    private static bool OpcoesDaFonteCabemNoAlvo(
        DadoDoCatalogo alvo, DadoDoCatalogo fonte, IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos) =>
        fonte.Dominio == alvo.Dominio
        && (ValoresDoDominio(fonte, dominiosDinamicos), ValoresDoDominio(alvo, dominiosDinamicos)) switch
        {
            (null, null) => fonte.FonteValores == alvo.FonteValores,
            ({ } daFonte, { } doAlvo) => daFonte.IsSubsetOf(doAlvo),
            _ => false,
        };

    /// <summary>Os valores enumerados do domínio do dado — do catálogo ou do processo —; nulo no domínio por formato.</summary>
    private static IReadOnlySet<string>? ValoresDoDominio(DadoDoCatalogo dado, IReadOnlyDictionary<string, DominioDeValores> dominiosDinamicos) =>
        dado.Valores is { Count: > 0 } estaticos
            ? estaticos.Select(static v => v.Codigo).ToHashSet(StringComparer.Ordinal)
            : dominiosDinamicos.TryGetValue(dado.Codigo, out DominioDeValores? dinamico) ? dinamico.Valores : null;
}
