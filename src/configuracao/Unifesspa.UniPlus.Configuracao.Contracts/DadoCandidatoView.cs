namespace Unifesspa.UniPlus.Configuracao.Contracts;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// DTO read-only de <c>DadoCandidato</c> para consumo cross-módulo via
/// <see cref="IDadoCandidatoReader"/> (ADR-0056, ADR-0111, refinada pela ADR-0116).
/// Expõe o metadado do dado — domínio, origem, cardinalidade, ponto de resolução,
/// binding e o(s) conjunto(s) de valores — que o Módulo Seleção lê ao validar um
/// predicado de gatilho ou de desempate. Não carrega valor de candidato algum.
/// </summary>
/// <param name="Id">Identificador único (Guid v7).</param>
/// <param name="Codigo">Código do dado, chave natural (ex.: "COR_RACA", "MODALIDADE").</param>
/// <param name="Nome">Rótulo legível do dado.</param>
/// <param name="Descricao">O que o dado significa, para quem analisa a inscrição; obrigatória no catálogo e congelada pela Seleção no dado coletado e no derivado.</param>
/// <param name="Dominio">Tipo do dado: sim ou não, opção, número, texto, data ou endereço.</param>
/// <param name="Origem">Origem do dado: calculado, declarado ou de integração.</param>
/// <param name="Cardinalidade">Quantidade de valores: um valor ou vários valores.</param>
/// <param name="ValoresDominio">
/// Os códigos dos valores de um categórico de fonte global ou de tipos de deficiência, na ordem de
/// <paramref name="ValoresDominioDeclarados"/>, ou <see langword="null"/> quando o dado não tem
/// valores no catálogo.
/// </param>
/// <param name="PontoResolucao">Código canônico da fase (<c>TipoFaseCatalogo</c>) em que o valor do dado fica conhecido.</param>
/// <param name="Binding">Referência de onde/como o valor é produzido, no formato <c>"{PREFIXO}:{REFERENCIA}"</c>.</param>
/// <param name="ValoresDominioDeclarados">
/// Descrição por valor de um categórico estático (ADR-0116), ou <see langword="null"/>
/// quando o dado não tem valores no catálogo — booleano/numérico, ou categórico de
/// escopo-processo. No dado de fonte TIPOS_DE_DEFICIENCIA, os valores são os tipos do cadastro de
/// tipos de deficiência, com o removido inativo. Ordenada por <c>Ordem</c> e depois por <c>Codigo</c>.
/// </param>
/// <param name="FonteValores">
/// De onde vêm os valores de um dado de opção (ADR-0136), ou <see langword="null"/> em todo dado que não é de opção. O consumidor decide por ela,
/// nunca pelo código do dado.
/// </param>
/// <param name="Ativo">
/// Dado inativo não aceita vínculo novo; o processo que já o usa continua com ele (ADR-0136).
/// </param>
/// <param name="Formato">
/// Formato da resposta do dado de texto, com código e rótulo (LIVRE, CPF, EMAIL, TELEFONE, CEP,
/// NOME_PESSOA) —, ou <see langword="null"/> quando o dado não é de texto.
/// </param>
/// <param name="Escopo">
/// De quem é o dado, com código e rótulo (CANDIDATO, MEMBRO_GRUPO). O de membro de grupo só é
/// respondido dentro do grupo.
/// </param>
/// <param name="ClassificacaoProtecao">
/// Classificação de proteção de dados do dado, com código e rótulo (PUBLICO, INTERNO, PESSOAL,
/// IDENTIFICADOR, SENSIVEL), na escala da ADR-0081 (ADR-0136). A Seleção congela este valor no
/// dado coletado ao aplicar o modelo ou editar o formulário (ADR-0136).
/// </param>
/// <param name="HipoteseLegal">
/// Hipótese legal de tratamento do dado, com código e rótulo. A Seleção a congela no
/// dado coletado e no derivado, como a classificação (ADR-0154).
/// </param>
/// <param name="FinalidadeTratamento">Para que o dado é tratado; congelada junto da hipótese legal (ADR-0154).</param>
/// <param name="ComponenteExibicao">
/// Como a tela exibe o valor quando o modo não se deduz do tipo, do formato nem da classificação, com código e rótulo
/// (MOEDA, SITUACAO) —, ou <see langword="null"/> quando o dado não declara. A Seleção o congela com a descrição.
/// </param>
/// <param name="ProtecaoAprovada">
/// Se a proteção de dados aprovou a classificação, a finalidade e a hipótese legal do dado (ADR-0153). O dado sem a
/// aprovação não aceita vínculo novo no processo e bloqueia a publicação e a retificação do processo que o usa.
/// </param>
public sealed record DadoCandidatoView(
    Guid Id,
    string Codigo,
    string Nome,
    string Descricao,
    CodigoComRotulo<TipoDoDado> Dominio,
    CodigoComRotulo<OrigemDado> Origem,
    CodigoComRotulo<QuantidadeDeValores> Cardinalidade,
    IReadOnlyList<string>? ValoresDominio,
    string PontoResolucao,
    string Binding,
    IReadOnlyList<DadoValorDominioViewItem>? ValoresDominioDeclarados,
    CodigoComRotulo<FonteValoresDado>? FonteValores,
    bool Ativo,
    CodigoComRotulo<ClassificacaoDeProtecao> ClassificacaoProtecao,
    CodigoComRotulo<HipoteseLegalTratamento> HipoteseLegal,
    string FinalidadeTratamento,
    bool ProtecaoAprovada,
    CodigoComRotulo<FormatoTexto>? Formato = null,
    CodigoComRotulo<EscopoDado>? Escopo = null,
    CodigoComRotulo<ComponenteDeExibicao>? ComponenteExibicao = null)
{
    /// <summary>
    /// Os códigos dos dados citados diretamente pelo cálculo do dado: no calculado por regra, os dados que as
    /// regras padrão citam; no calculado pelo sistema, os da tabela do sistema; no resumo de grupo, o campo
    /// resumido. Lista vazia, nunca nula, no dado coletado e no calculado sem dependência.
    /// </summary>
    public required IReadOnlyList<string> Dependencias { get; init; }
    public CodigoComRotulo<EscopoDado> Escopo { get; init; } = Escopo ?? CodigoComRotulo<EscopoDado>.De(EscopoDado.Candidato);
    [JsonIgnore] public EscopoDado EscopoValor => CatalogoDe<EscopoDado>.Obter(Escopo.Codigo);
    [JsonIgnore] public FormatoTexto? FormatoValor => Formato is null ? null : CatalogoDe<FormatoTexto>.Obter(Formato.Codigo);
    [JsonIgnore] public ComponenteDeExibicao? ComponenteExibicaoValor => ComponenteExibicao is null ? null : CatalogoDe<ComponenteDeExibicao>.Obter(ComponenteExibicao.Codigo);
    [JsonIgnore] public ClassificacaoDeProtecao ClassificacaoProtecaoValor => CatalogoDe<ClassificacaoDeProtecao>.Obter(ClassificacaoProtecao.Codigo);
    [JsonIgnore] public HipoteseLegalTratamento HipoteseLegalValor => CatalogoDe<HipoteseLegalTratamento>.Obter(HipoteseLegal.Codigo);
    [JsonIgnore] public TipoDoDado DominioValor => CatalogoDe<TipoDoDado>.Obter(Dominio.Codigo);
    [JsonIgnore] public OrigemDado OrigemValor => CatalogoDe<OrigemDado>.Obter(Origem.Codigo);
    [JsonIgnore] public QuantidadeDeValores CardinalidadeValor => CatalogoDe<QuantidadeDeValores>.Obter(Cardinalidade.Codigo);
    [JsonIgnore] public FonteValoresDado? FonteValoresValor => FonteValores is null ? null : CatalogoDe<FonteValoresDado>.Obter(FonteValores.Codigo);
}

/// <summary>
/// Um valor do conjunto fechado de um <see cref="DadoCandidatoView"/> categórico
/// estático (ADR-0116) — embutido, não um reader próprio, para evitar um segundo
/// round-trip cross-módulo.
/// </summary>
/// <param name="Codigo">Código do valor (ex.: "PRETA").</param>
/// <param name="Descricao">O nome da opção que o candidato escolhe — obrigatória quando o dado pai é DECLARADO.</param>
/// <param name="Ordem">Ordem de exibição sugerida.</param>
/// <param name="Ativo">Indica se o valor está ativo para novas seleções.</param>
/// <param name="Orientacao">O que o candidato precisa saber sobre a opção, mostrado abaixo dela.</param>
public sealed record DadoValorDominioViewItem(
    string Codigo,
    string? Descricao,
    int Ordem,
    bool Ativo,
    string? Orientacao = null);
