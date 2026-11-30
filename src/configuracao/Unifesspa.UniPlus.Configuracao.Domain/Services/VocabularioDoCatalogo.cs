namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que um predicado sobre dados do catálogo sabe avaliar, na Configuração: o descritor de cada dado
/// citável e o domínio dos categóricos cujos valores o catálogo não enumera. Compartilhado pelas regras
/// padrão dos derivados e pelos modelos de formulário, que conferem as regras contra o mesmo catálogo.
/// </summary>
public static class VocabularioDoCatalogo
{
    /// <summary>
    /// Os dados que um predicado sabe avaliar: booleano, numérico e categórico do candidato; o
    /// categórico global só quando já tem valores. É o vocabulário das regras padrão dos derivados,
    /// que não citam dado de membro de grupo.
    /// </summary>
    public static Dictionary<string, DescritorDadoCandidato> Descritores(IEnumerable<DadoCandidato> dados) =>
        Descritores(dados, static dado => dado.Escopo == EscopoDado.Candidato);

    /// <summary>
    /// O vocabulário das regras do formulário: o do candidato e os dados de membro de grupo, que o
    /// campo do grupo cita na mesma ocorrência. A citação de membro fora do grupo é do grafo do
    /// formulário.
    /// </summary>
    public static Dictionary<string, DescritorDadoCandidato> DescritoresDoFormulario(IEnumerable<DadoCandidato> dados) =>
        Descritores(dados, static _ => true);

    private static Dictionary<string, DescritorDadoCandidato> Descritores(IEnumerable<DadoCandidato> dados, Func<DadoCandidato, bool> noVocabulario)
    {
        ArgumentNullException.ThrowIfNull(dados);
        Dictionary<string, DadoCandidato> porCodigo = PorCodigo(dados);
        Dictionary<string, DescritorDadoCandidato> vocabulario = new(StringComparer.Ordinal);
        foreach (DadoCandidato dado in porCodigo.Values.Where(noVocabulario))
        {
            if (DescritorDe(dado, porCodigo) is { } descritor)
            {
                vocabulario[dado.Codigo] = descritor;
            }
        }

        return vocabulario;
    }

    private static DescritorDadoCandidato? DescritorDe(DadoCandidato dado, IReadOnlyDictionary<string, DadoCandidato> porCodigo)
    {
        if (TipoNoVocabulario(dado) is not { } tipo)
        {
            return null;
        }

        IReadOnlyList<string>? valores = tipo == TipoDominioDado.CategoricoEstatico
            ? [.. ValoresDe(dado, porCodigo).Select(static valor => valor.Codigo)]
            : null;
        return DescritorDadoCandidato.Criar(dado.Codigo, tipo, valores) is { IsSuccess: true } descritor ? descritor.Value : null;
    }

    /// <summary>
    /// O domínio do dado na matriz de operadores das regras, ou nulo quando o dado não é citável em regra configurada
    /// (texto, data e endereço).
    /// </summary>
    public static TipoDominioDado? TipoNoVocabulario(DadoCandidato dado) =>
        dado switch
        {
            { Dominio: TipoDoDado.SimOuNao } => TipoDominioDado.Booleano,
            { Dominio: TipoDoDado.Numerico } => TipoDominioDado.Numerico,
            { Dominio: TipoDoDado.Opcao, FonteValores: FonteValoresDado.Catalogo } => TipoDominioDado.CategoricoEstatico,
            { Dominio: TipoDoDado.Opcao } => TipoDominioDado.CategoricoDinamico,
            _ => null,
        };

    /// <summary>

    /// <summary>
    /// O domínio dos categóricos cujos valores o catálogo não enumera. UF e município de residência
    /// vêm do Geo e são conferidos como em qualquer processo; as opções do processo, as modalidades
    /// e os municípios do FADA só existem no processo, que confere a regra de novo quando a copia.
    /// Os tipos de deficiência vivem em outro cadastro, e a Seleção confere contra ele o código que a
    /// regra cita quando aplica o modelo.
    /// </summary>
    public static Dictionary<string, DominioDeValores> DominiosDinamicos(IEnumerable<DadoCandidato> dados)
    {
        ArgumentNullException.ThrowIfNull(dados);
        Dictionary<string, DominioDeValores> dominios = new(StringComparer.Ordinal);
        foreach (DadoCandidato dado in dados.Where(static dado => dado.Dominio == TipoDoDado.Opcao))
        {
            if (DominioPelaFonte(dado.FonteValores) is { } dominio)
            {
                dominios[dado.Codigo] = dominio;
            }
        }

        return dominios;
    }

    private static DominioDeValores? DominioPelaFonte(FonteValoresDado? fonte) =>
        fonte switch
        {
            FonteValoresDado.UnidadesFederativas => DominioDeValores.Enumerado(ReferenciaCidadeGeo.Ufs),
            FonteValoresDado.Municipios => DominioDeValores.PorFormato(ReferenciaCidadeGeo.EhCodigoMunicipioValido),
            FonteValoresDado.OpcoesDoProcesso or FonteValoresDado.Modalidade or FonteValoresDado.MunicipiosDoFada
                or FonteValoresDado.TiposDeDeficiencia or FonteValoresDado.MunicipiosProvaPresencial
                => DominioDeValores.PorFormato(static _ => true),
            _ => null,
        };

    /// <summary>
    /// Como cada dado citado e não perguntado se apresenta: o nome e o tipo de campo que o domínio
    /// admite. O código que o catálogo não tem fica de fora.
    /// </summary>
    public static Dictionary<string, ApresentacaoDoDado> ApresentacaoDos(IEnumerable<DadoCandidato> dados, IEnumerable<string> codigos)
    {
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(codigos);
        Dictionary<string, DadoCandidato> porCodigo = PorCodigo(dados);
        return codigos
            .Where(porCodigo.ContainsKey)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(static codigo => codigo, codigo => Apresentacao(porCodigo[codigo]), StringComparer.Ordinal);
    }

    private static ApresentacaoDoDado Apresentacao(DadoCandidato dado) =>
        ApresentacaoDoDado.DoCatalogo(
            dado.Codigo,
            dado.Nome,
            dado.Dominio,
            dado.Cardinalidade,
            dado.FonteValores);

    /// <summary>O catálogo como as regras do formulário o conferem, por código (<see cref="DadoDoCatalogo"/>).</summary>
    public static Dictionary<string, DadoDoCatalogo> ParaRegras(IEnumerable<DadoCandidato> dados)
    {
        ArgumentNullException.ThrowIfNull(dados);
        Dictionary<string, DadoCandidato> porCodigo = PorCodigo(dados);
        return porCodigo.Values.ToDictionary(static dado => dado.Codigo, dado => DadoParaRegras(dado, porCodigo), StringComparer.Ordinal);
    }

    private static DadoDoCatalogo DadoParaRegras(DadoCandidato dado, IReadOnlyDictionary<string, DadoCandidato> porCodigo) =>
        new(
            dado.Codigo,
            dado.Nome,
            dado.Dominio,
            dado.Cardinalidade,
            dado.Origem,
            dado.Binding,
            dado.FonteValores,
            dado.Escopo,
            dado.Ativo,
            [.. ValoresDe(dado, porCodigo).Select(static valor => new ValorDoCatalogo(valor.Codigo, valor.Descricao, valor.Ativo))],
            dado.Aprovacao.EstaAprovada);

    /// <summary>
    /// Os valores do dado: os próprios, ou, no agregado sobre grupo repetível, os do dado de membro
    /// que ele resume (ADR-0138) — o agregado não tem valores próprios. A regra única para quem lê o
    /// domínio efetivo de um dado: o vocabulário, a conferência das regras e o contrato que a Seleção
    /// lê. A manutenção do administrador mostra o que cada dado guarda; os valores do agregado são
    /// mantidos no dado de membro.
    /// </summary>
    public static IReadOnlyCollection<DadoValorDominio> ValoresDe(DadoCandidato dado, IReadOnlyDictionary<string, DadoCandidato> porCodigo)
    {
        ArgumentNullException.ThrowIfNull(dado);
        ArgumentNullException.ThrowIfNull(porCodigo);
        return dado.DadoDeMembroAgregado is { } membro && porCodigo.TryGetValue(membro, out DadoCandidato? doMembro)
            ? doMembro.ValoresDominioDeclarados
            : dado.ValoresDominioDeclarados;
    }

    /// <summary>
    /// Os agregados do catálogo sobre os grupos do modelo: os que agregam um campo de algum grupo, com
    /// a operação que o domínio do dado de membro dá (ADR-0138), em ordem de código.
    /// </summary>
    public static IReadOnlyList<DefinicaoAgregado> AgregadosDosGrupos(IEnumerable<DadoCandidato> dados, IEnumerable<GrupoDoModelo> grupos)
    {
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(grupos);
        Dictionary<string, DadoCandidato> porCodigo = PorCodigo(dados);
        Dictionary<string, string> grupoDoCampo = grupos
            .SelectMany(static grupo => grupo.Subitens.Select(subitem => (Campo: subitem.DadoCodigo, Grupo: grupo.Codigo)))
            .ToDictionary(static campoEGrupo => campoEGrupo.Campo, static campoEGrupo => campoEGrupo.Grupo, StringComparer.Ordinal);
        return [.. porCodigo.Values
            .Where(dado => dado.DadoDeMembroAgregado is { } membro && grupoDoCampo.ContainsKey(membro) && porCodigo.ContainsKey(membro))
            .OrderBy(static dado => dado.Codigo, StringComparer.Ordinal)
            .Select(dado => (Agregado: dado.Codigo, Membro: dado.DadoDeMembroAgregado!,
                Operacao: AgregadoDeGrupo.OperacaoDoDominio(porCodigo[dado.DadoDeMembroAgregado!].Dominio)))
            .Where(static definicao => definicao.Operacao is not null)
            .Select(definicao => new DefinicaoAgregado(definicao.Agregado, grupoDoCampo[definicao.Membro], definicao.Membro, definicao.Operacao!.Value))];
    }

    /// <summary>
    /// As opções que o catálogo oferece a cada campo de seleção do modelo, na ordem de apresentação: os
    /// valores ativos do dado — os do dado de membro, no agregado — ou as UFs. Nulas quando as opções
    /// só existem no processo (as que ele declara, as modalidades, os municípios do FADA) ou vêm do
    /// Geo pela UF, e nos campos que não são categóricos.
    /// </summary>
    public static Dictionary<string, IReadOnlyList<ValorSelecionavel>?> OpcoesDoModelo(IEnumerable<DadoCandidato> dados, ConteudoDoModelo conteudo)
    {
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(conteudo);
        Dictionary<string, DadoCandidato> porCodigo = PorCodigo(dados);
        Dictionary<string, IReadOnlyList<ValorSelecionavel>?> opcoes = new(StringComparer.Ordinal);
        foreach (string campo in conteudo.Campos().Select(static item => item.DadoCodigo))
        {
            opcoes[campo] = porCodigo.TryGetValue(campo, out DadoCandidato? dado) ? OpcoesDoCatalogo(dado, porCodigo) : null;
        }

        return opcoes;
    }

    private static List<ValorSelecionavel>? OpcoesDoCatalogo(DadoCandidato dado, IReadOnlyDictionary<string, DadoCandidato> porCodigo)
    {
        if (dado.Dominio != TipoDoDado.Opcao)
        {
            return null;
        }

        return dado.FonteValores switch
        {
            FonteValoresDado.Catalogo => OpcoesDosValoresAtivos(dado, porCodigo),
            FonteValoresDado.UnidadesFederativas => OpcoesDasUnidadesFederativas(),
            _ => null,
        };
    }

    private static List<ValorSelecionavel> OpcoesDosValoresAtivos(DadoCandidato dado, IReadOnlyDictionary<string, DadoCandidato> porCodigo) =>
        [.. ValoresDe(dado, porCodigo)
            .Where(static valor => valor.Ativo)
            .OrderBy(static valor => valor.Ordem)
            .ThenBy(static valor => valor.Codigo, StringComparer.Ordinal)
            .Select(static valor => new ValorSelecionavel(valor.Codigo, valor.Descricao, valor.Ordem, valor.Orientacao))];

    private static List<ValorSelecionavel> OpcoesDasUnidadesFederativas() =>
        [.. ReferenciaCidadeGeo.UnidadesFederativas.Select(static (uf, ordem) => new ValorSelecionavel(uf.Sigla, uf.Nome, ordem))];

    /// <summary>
    /// Os códigos que cada campo de seleção do modelo oferta, das opções do catálogo: a resposta fora
    /// deles não vale, na pré-visualização e no formulário apresentado.
    /// </summary>
    public static Dictionary<string, IReadOnlySet<string>> Ofertas(IReadOnlyDictionary<string, IReadOnlyList<ValorSelecionavel>?> opcoes)
    {
        ArgumentNullException.ThrowIfNull(opcoes);
        return opcoes
            .Where(static campo => campo.Value is not null)
            .ToDictionary(static campo => campo.Key, static campo => (IReadOnlySet<string>)campo.Value!.Select(static valor => valor.Codigo).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
    }

    private static Dictionary<string, DadoCandidato> PorCodigo(IEnumerable<DadoCandidato> dados) =>
        dados.ToDictionary(static dado => dado.Codigo, StringComparer.Ordinal);

    /// <summary>
    /// As dependências de cada derivado que o catálogo sabe derivar: os dados citados pelas regras
    /// padrão do derivado por regra, e os declarados pelo mecanismo do derivado do sistema. O derivado
    /// por regra sem regra padrão não entra — quem o deriva é o processo.
    /// </summary>
    public static Dictionary<string, IReadOnlyCollection<string>> Derivacoes(IEnumerable<DadoCandidato> dados) =>
        DerivadosDoSistema.ComAsDoSistema(DerivacoesDosDados(dados).Select(static derivacao => KeyValuePair.Create(derivacao.CodigoDado, derivacao.DependenciasDeclaradas)));

    /// <summary>O formato da resposta de cada dado de texto, em token canônico.</summary>
    public static Dictionary<string, string> Formatos(IEnumerable<DadoCandidato> dados)
    {
        ArgumentNullException.ThrowIfNull(dados);
        return dados
            .Where(static dado => dado.Formato is not null)
            .ToDictionary(static dado => dado.Codigo, static dado => dado.Formato!.Value.Codigo(), StringComparer.Ordinal);
    }

    /// <summary>
    /// As regras de derivação que o catálogo sabe aplicar: as regras padrão de cada derivado por
    /// regra, booleano ou categórico, com as dependências citadas por elas. O catálogo as conferiu ao
    /// gravá-las, então uma recusa aqui é defeito.
    /// </summary>
    public static IReadOnlyList<DerivacaoDoDado> DerivacoesDosDados(IEnumerable<DadoCandidato> dados)
    {
        ArgumentNullException.ThrowIfNull(dados);
        return [.. dados
            .Where(static dado => dado.RegrasPadrao.Count > 0 && VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.RegraDeDerivacao))
            .Select(static dado =>
            {
                string[] dependencias = [.. dado.RegrasPadrao.SelectMany(static regra => regra.DadosCitados).Distinct(StringComparer.Ordinal)];
                Result<DerivacaoDoDado> derivacao = dado.Dominio == TipoDoDado.SimOuNao
                    ? DerivacaoDoDado.CriarBooleana(dado.Codigo, dado.RegrasPadrao, dependencias)
                    : DerivacaoDoDado.Criar(dado.Codigo, dado.RegrasPadrao, dependencias, [.. dado.ValoresDominioDeclarados.Select(static valor => valor.Codigo)]);
                return derivacao.IsSuccess
                    ? derivacao.Value!
                    : throw new InvalidOperationException($"As regras padrão gravadas de '{dado.Codigo}' não formam uma derivação: {derivacao.Error!.Message}");
            })];
    }
}
