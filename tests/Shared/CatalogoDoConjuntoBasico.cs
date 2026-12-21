namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// O catálogo dos dados do conjunto básico do candidato, como o seed o define, para os testes cujo
/// catálogo é montado à mão: o formulário de inscrição coleta esses dados, e a escrita e a
/// publicação os conferem contra o catálogo.
/// </summary>
internal static class CatalogoDoConjuntoBasico
{
    /// <summary>O catálogo dado, completado com os dados do conjunto básico que ele não traz.</summary>
    public static IReadOnlyList<DadoCandidatoView> Com(IEnumerable<DadoCandidatoView> catalogo)
    {
        List<DadoCandidatoView> lista = [.. catalogo];
        HashSet<string> presentes = new(lista.Select(static f => f.Codigo), StringComparer.Ordinal);
        return [.. lista, .. Dados.Concat(Modalidades).Where(f => !presentes.Contains(f.Codigo))];
    }

    /// <summary>
    /// Os valores selecionáveis dados, completados com os que a publicação congela para os campos de
    /// seleção do conjunto básico: os do catálogo, e as UFs do Geo para os campos de UF.
    /// </summary>
    public static Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> ComValoresCongelados(
        IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>? valores = null)
    {
        Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> completos = new(valores ?? new Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>(), StringComparer.Ordinal);
        foreach (DadoCandidatoView dado in Dados.Where(static f => f.DominioValor == TipoDoDado.Opcao && f.FonteValoresValor != FonteValoresDado.Municipios))
        {
            completos.TryAdd(dado.Codigo, dado.FonteValoresValor == FonteValoresDado.UnidadesFederativas
                ? [.. ReferenciaCidadeGeo.UnidadesFederativas.Select(static (uf, ordem) => new ValorDominioDeclaradoCongelado(uf.Sigla, uf.Nome, ordem))]
                : [.. dado.ValoresDominioDeclarados!.Select(static v => new ValorDominioDeclaradoCongelado(v.Codigo, v.Descricao, v.Ordem))]);
        }

        return completos;
    }

    /// <summary>Dados de modalidade presentes no catálogo vivo usado pelos cenários.</summary>
    public static IReadOnlyList<DadoCandidatoView> Modalidades { get; } =
    [
        Modalidade("MODALIDADE", "INSCRICAO", "REGRA_DE_CALCULO:MODALIDADE", QuantidadeDeValores.VariosValores),
        Modalidade("MODALIDADE_CONVOCACAO", "RESULTADO_FINAL", "CLASSIFICACAO:MODALIDADE_CONVOCACAO", QuantidadeDeValores.ValorUnico),
    ];

    private static DadoCandidatoView Modalidade(string codigo, string fase, string binding, QuantidadeDeValores cardinalidade) => new(
        Guid.NewGuid(), codigo, codigo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao),
        CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(cardinalidade), null,
        fase, binding, null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Modalidade), Ativo: true,
        ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")),
        HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
        FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    /// <summary>Os dados do conjunto básico.</summary>
    public static IReadOnlyList<DadoCandidatoView> Dados { get; } =
    [
        Texto("NOME", "LIVRE", classificacao: "IDENTIFICADOR"),
        Declarado("DESEJA_NOME_SOCIAL", TipoDoDado.SimOuNao),
        Texto("NOME_SOCIAL", "NOME_PESSOA", classificacao: "IDENTIFICADOR"),
        Categorico("NACIONALIDADE", "NATO", "NATURALIZADO", "ESTRANGEIRO"),
        Texto("CPF", "CPF", classificacao: "IDENTIFICADOR"),
        Categorico("DOCUMENTO_IDENTIFICACAO", "RG", "CIN", "CNH", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "PASSAPORTE", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR"),
        Texto("CIN_NUMERO", "CPF", classificacao: "IDENTIFICADOR"),
        Texto("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "LIVRE"),
        Geo("DOCUMENTO_IDENTIFICACAO_UF", FonteValoresDado.UnidadesFederativas),
        Declarado("DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO", TipoDoDado.Data),
        Declarado("CIN_TEM_DATA_DE_VALIDADE", TipoDoDado.SimOuNao),
        Declarado("CIN_DATA_VALIDADE", TipoDoDado.Data),
        Declarado("IDADE_NA_DATA_DO_ENVIO", TipoDoDado.Numerico) with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = "ATRIBUTO_CANDIDATO:IDADE_NA_DATA_DO_ENVIO", PontoResolucao = "INSCRICAO" },
        Texto("RG_NUMERO", "LIVRE", classificacao: "IDENTIFICADOR"),
        Categorico("RG_ORGAO_EMISSOR", "SSP", "PC", "DETRAN", "IFP", "PM", "CBM", "EB", "MB", "FAB", "DPF", "MRE", "OUTRO"),
        Categorico("CIN_ORGAO_EMISSOR", "SSP", "PC", "DETRAN", "IFP", "PM", "CBM", "EB", "MB", "FAB", "DPF", "MRE", "OUTRO"),
        Texto("RG_ORGAO_EMISSOR_OUTRO", "LIVRE"),
        Geo("RG_UF", FonteValoresDado.UnidadesFederativas),
        Declarado("RG_DATA_EMISSAO", TipoDoDado.Data),
        Texto("PASSAPORTE_NUMERO", "LIVRE", classificacao: "IDENTIFICADOR"),
        Texto("RNM_NUMERO", "LIVRE", classificacao: "IDENTIFICADOR"),
        Declarado("DATA_NASCIMENTO", TipoDoDado.Data),
        Geo("NATURALIDADE_UF", FonteValoresDado.UnidadesFederativas),
        Geo("NATURALIDADE_MUNICIPIO", FonteValoresDado.Municipios),
        Texto("NOME_MAE", "NOME_PESSOA"),
        Texto("NOME_PAI", "NOME_PESSOA"),
        Categorico("ESTADO_CIVIL", "SOLTEIRO", "CASADO", "UNIAO_ESTAVEL", "SEPARADO", "DIVORCIADO", "VIUVO"),
        Categorico("SEXO", "FEMININO", "MASCULINO", "INTERSEXO"),
        Categorico("SEXO_CIVIL", "FEMININO", "MASCULINO"),
        Sensivel("IDENTIDADE_GENERO", "PESSOA_CIS", "PESSOA_TRANSGENERO", "TRAVESTI", "TRANSEXUAL", "PESSOA_NAO_BINARIA", "PREFIRO_NAO_INFORMAR"),
        Sensivel("ORIENTACAO_SEXUAL", "HETEROSSEXUAL", "HOMOSSEXUAL", "BISSEXUAL", "ASSEXUAL", "PANSEXUAL", "PREFIRO_NAO_INFORMAR"),
        Categorico("COR_RACA", "BRANCA", "PRETA", "PARDA", "AMARELA", "INDIGENA", "NAO_INFORMADO"),
        Texto("EMAIL", "EMAIL"),
        Texto("TELEFONE", "TELEFONE"),
        Categorico("TIPO_ENDERECO", "URBANO", "RURAL", "ALDEIA", "COMUNIDADE", "QUILOMBO", "VILA", "OUTRO"),
        Texto("NOME_COMUNIDADE", "LIVRE"),
        Declarado("ENDERECO_RESIDENCIAL", TipoDoDado.Endereco),
    ];

    private static DadoCandidatoView Declarado(
        string codigo, TipoDoDado dominio, string? formato = null, FonteValoresDado? fonte = null,
        IReadOnlyList<string>? valores = null, string classificacao = "PESSOAL") =>
        new(Guid.CreateVersion7(), codigo, codigo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(dominio), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), valores, "INSCRICAO", $"CAMPO_FORMULARIO:{codigo}",
            valores?.Select(static (v, ordem) => new DadoValorDominioViewItem(v, v, ordem, true)).ToList(), (fonte is { } fonteInformada ? CodigoComRotulo<FonteValoresDado>.De(fonteInformada) : null), Ativo: true,
            ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter(classificacao)), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, Formato: formato is null ? null : CodigoComRotulo<FormatoTexto>.De(CatalogoDe<FormatoTexto>.Obter(formato)), ProtecaoAprovada: true)
        { Dependencias = [] };

    private static DadoCandidatoView Texto(string codigo, string formato, string classificacao = "PESSOAL") =>
        Declarado(codigo, TipoDoDado.Texto, formato, classificacao: classificacao);

    private static DadoCandidatoView Geo(string codigo, FonteValoresDado fonte) => Declarado(codigo, TipoDoDado.Opcao, fonte: fonte);

    private static DadoCandidatoView Categorico(string codigo, params string[] valores) =>
        Declarado(codigo, TipoDoDado.Opcao, fonte: FonteValoresDado.Catalogo, valores: valores);

    private static DadoCandidatoView Sensivel(string codigo, params string[] valores) =>
        Declarado(codigo, TipoDoDado.Opcao, fonte: FonteValoresDado.Catalogo, valores: valores, classificacao: "SENSIVEL");
}
