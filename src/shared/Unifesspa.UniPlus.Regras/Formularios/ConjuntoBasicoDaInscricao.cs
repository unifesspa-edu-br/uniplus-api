namespace Unifesspa.UniPlus.Regras.Formularios;

using System.Collections.Frozen;
using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Serializacao;

/// <summary>
/// O conjunto básico de dados do candidato que todo formulário de inscrição coleta, na seção
/// reservada <see cref="CodigoDaSecao"/>, a primeira do formulário: a identificação, a filiação, os
/// contatos e a residência — o tipo de localidade antes do endereço —, com a exibição e a
/// obrigatoriedade de cada item.
/// </summary>
/// <remarks>
/// A seção e os itens estão na forma de entrada, para passarem pela mesma escrita dos demais itens
/// e herdarem do catálogo o formato e a origem dos valores. O que foi gravado num formulário ou
/// num modelo é a referência dele; a constante só vale onde ainda não há seção.
/// </remarks>
public static class ConjuntoBasicoDaInscricao
{
    public const string CodigoDaSecao = "DADOS_BASICOS";

    /// <summary>O CPF do candidato, obrigatório de todos, inclusive do estrangeiro, e que tem de ser o do dono da inscrição.</summary>
    public const string Cpf = "CPF";

    /// <summary>O número da CIN, igual ao CPF do titular.</summary>
    public const string CinNumero = "CIN_NUMERO";

    /// <summary>O nome civil do candidato, que tem de ser o do login.</summary>
    public const string Nome = "NOME";

    /// <summary>Se o candidato deseja usar nome social.</summary>
    public const string DesejaNomeSocial = "DESEJA_NOME_SOCIAL";

    /// <summary>O nome social do candidato, que tem de ser o da conta.</summary>
    public const string NomeSocial = "NOME_SOCIAL";

    /// <summary>
    /// O formato com que a resposta do dado é conferida. O nome civil vem do login e se confere pela
    /// igualdade com ele, não por formato: o formato congelado num formulário publicado não o alcança.
    /// </summary>
    public static string? FormatoDaResposta(string dadoCodigo, string? formato) =>
        string.Equals(dadoCodigo, Nome, StringComparison.Ordinal) ? null : formato;

    /// <summary>
    /// A ajuda com que o campo é publicado. O nome social vem da conta em toda inscrição, inclusive na
    /// de formulário já gravado ou publicado sem essa orientação: a ajuda acompanha a regra, não a
    /// versão do formulário. A regra é do formulário que serve à fase de inscrição; fora dele, vale a ajuda gravada.
    /// </summary>
    public static string? AjudaDoCampo(DeclaracaoDoFormulario declaracao, string dadoCodigo, string? ajuda) =>
        declaracao.ServeAFaseDeInscricao && string.Equals(dadoCodigo, NomeSocial, StringComparison.Ordinal)
            ? AjudaDoNomeSocial
            : ajuda;

    private const string Nacionalidade = "NACIONALIDADE";
    private const string Estrangeiro = "ESTRANGEIRO";
    private const string TipoDeLocalidade = "TIPO_ENDERECO";

    private const string AjudaDoNomeSocial =
        "Vem da sua conta e não pode ser alterado aqui. Para cadastrar ou alterar, salve a inscrição, acesse Meu perfil no menu da sua conta e depois volte para concluir.";

    /// <summary>
    /// Quantos anos antes do envio a data de nascimento e a de emissão do RG ainda são plausíveis: o
    /// limite de sanidade acima da maior longevidade registrada.
    /// </summary>
    private const int AnosDePlausibilidadeDaData = 120;

    /// <summary>Os tipos de localidade em que se pede o nome da aldeia, da comunidade ou do quilombo.</summary>
    private static readonly string[] LocalidadesComComunidade = ["ALDEIA", "COMUNIDADE", "QUILOMBO"];

    private static readonly string CampoDeSelecao = TipoDeCampo.EscolhaUnica.Codigo();
    private static readonly string CampoDeTexto = TipoDeCampo.Texto.Codigo();
    private static readonly string CampoDeData = TipoDeCampo.Data.Codigo();
    private static readonly string Sempre = TipoObrigatoriedade.Sempre.Codigo();
    private static readonly IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> QuandoNaoEstrangeiro = Quando(Nacionalidade, Operador.Diferente.Codigo(), Estrangeiro);

    private static readonly IReadOnlyList<RestricaoValorInput> DataPlausivel =
    [
        new(TipoRestricaoValor.FaixaDeData.Codigo(),
            DataMinima: new LimiteDeDataInput(RestricaoValorJson.AncoraEnvio, Anos: -AnosDePlausibilidadeDaData),
            DataMaxima: new LimiteDeDataInput(RestricaoValorJson.AncoraEnvio)),
    ];

    /// <summary>A seção reservada, a primeira página do formulário de inscrição.</summary>
    public static PaginaDoFormularioInput Secao { get; } =
        new(CodigoDaSecao, 0, TipoPaginaFormulario.Secao.Codigo(), new ApresentacaoDaPaginaInput("Dados do candidato"));

    /// <summary>Os itens da seção, na ordem em que são coletados.</summary>
    public static IReadOnlyList<DadoColetadoInput> Itens { get; } = MontarItens();

    /// <summary>O único item básico que admite ajustar as opções permitidas.</summary>
    public const string ItemComOpcoesConfiguraveis = "DOCUMENTO_IDENTIFICACAO";

    /// <summary>Os códigos dos dados do conjunto básico.</summary>
    public static IReadOnlySet<string> Dados { get; } = Itens.Select(static i => i.DadoCodigo).ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// A referência dos itens básicos: o gravado na seção reservada de um formulário ou de um
    /// modelo, normalizado, e o do conjunto básico onde ele ainda não foi gravado. O item básico
    /// gravado fora da seção não é referência: o envio que o repete é recusado como alteração.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A normalização é pura: a ordem segue sempre a sequência do conjunto básico, renumerada a partir
    /// da menor ordem gravada, e o rótulo vem do conjunto; o restante do item gravado é preservado.
    /// Assim, o item gravado antes de uma mudança na sequência ou nos rótulos do conjunto volta a ela.
    /// </para>
    /// <para>
    /// O item básico que falta numa seção já gravada — por ter entrado no conjunto depois — ocupa a
    /// posição que o conjunto lhe dá: o que vem depois da seção desloca-se em
    /// <see cref="MesclarItens"/>. Sem nenhum item básico gravado, o conjunto básico vale como é.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<DadoColetadoInput> Referencia(IEnumerable<DadoColetadoInput> gravados)
    {
        ArgumentNullException.ThrowIfNull(gravados);
        Dictionary<string, DadoColetadoInput> porCodigo = BasicosGravadosNaSecao(gravados);
        if (porCodigo.Count == 0)
        {
            return Itens;
        }

        int inicio = porCodigo.Values.Select(static g => g.Ordem).OfType<int>().DefaultIfEmpty(0).Min();
        return [.. Itens.Select((canonico, posicao) =>
            ComOrdemERotuloDoConjunto(porCodigo.GetValueOrDefault(canonico.DadoCodigo) ?? canonico, canonico, inicio + posicao))];
    }

    private static Dictionary<string, DadoColetadoInput> BasicosGravadosNaSecao(IEnumerable<DadoColetadoInput> gravados) =>
        gravados
            .Where(static g => g is not null && Dados.Contains(g.DadoCodigo) && EhDaSecao(g.PaginaCodigo))
            .DistinctBy(static g => g.DadoCodigo, StringComparer.Ordinal)
            .ToDictionary(static g => g.DadoCodigo, StringComparer.Ordinal);

    private static DadoColetadoInput ComOrdemERotuloDoConjunto(DadoColetadoInput gravado, DadoColetadoInput canonico, int ordem) =>
        AtualizarCondicoesDoDocumento(gravado, canonico) with { Ordem = ordem, Apresentacao = ComRotuloDe(gravado.Apresentacao, canonico.Apresentacao) };

    private static DadoColetadoInput AtualizarCondicoesDoDocumento(DadoColetadoInput gravado, DadoColetadoInput canonico) =>
        DocumentoDeIdentificacaoDaInscricao.ItensCondicionadosAoSeletor.Contains(gravado.DadoCodigo, StringComparer.Ordinal) && gravado.Regras is not null && canonico.Regras is not null
            ? gravado with { Regras = gravado.Regras with { Exibicao = canonico.Regras.Exibicao, Obrigatoriedade = canonico.Regras.Obrigatoriedade } }
            : gravado;

    private static ApresentacaoDoCampoInput? ComRotuloDe(ApresentacaoDoCampoInput? gravada, ApresentacaoDoCampoInput? canonica) =>
        (gravada ?? canonica) is { } apresentacao ? apresentacao with { Rotulo = canonica?.Rotulo } : null;

    /// <summary>A seção gravada num formulário ou num modelo, ou a do conjunto básico.</summary>
    public static PaginaDoFormularioInput SecaoDe(IEnumerable<PaginaDoFormularioInput> gravadas)
    {
        ArgumentNullException.ThrowIfNull(gravadas);
        return gravadas.FirstOrDefault(static e => e is not null && EhDaSecao(e.Codigo)) ?? Secao;
    }

    /// <summary>
    /// Mescla os itens enviados com os da seção de <paramref name="referencia"/>: os itens básicos
    /// entram pela referência, e os itens e grupos do cliente sobem acima da seção só quando alguma
    /// ordem deles colide com a dela. Recusa o item básico enviado que difere da referência,
    /// e o item ou o grupo do cliente na seção reservada.
    /// </summary>
    public static (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, List<FieldError> Erros) MesclarItens(
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<GrupoColetadoInput> grupos, IReadOnlyList<DadoColetadoInput> referencia)
    {
        ArgumentNullException.ThrowIfNull(enviados);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(referencia);

        int deslocamento = DeslocamentoDoQueVemDepoisDaSecao(enviados, grupos, referencia);
        List<FieldError> erros = [.. RepeticaoDoItemBasico.Conferir(enviados, referencia), .. RecusasDoClienteNaSecaoReservada(enviados, grupos)];
        IReadOnlyList<GrupoColetadoInput> gruposMesclados = [.. grupos.Select(g => g is null ? g! : g with { Ordem = g.Ordem + deslocamento })];
        return (ItensMesclados(enviados, referencia, deslocamento), gruposMesclados, erros);
    }

    private static IEnumerable<FieldError> RecusasDoClienteNaSecaoReservada(
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<GrupoColetadoInput> grupos) =>
    [
        .. enviados.Index().Where(static p => ItemDoClienteNaSecaoReservada(p.Item)).Select(static p => SecaoReservada($"itens[{p.Index}].paginaCodigo")),
        .. grupos.Index().Where(static p => p.Item is { } grupo && EhDaSecao(grupo.PaginaCodigo)).Select(static p => SecaoReservada($"grupos[{p.Index}].paginaCodigo")),
    ];

    private static bool ItemDoClienteNaSecaoReservada(DadoColetadoInput? item) =>
        item is not null && !Dados.Contains(item.DadoCodigo) && EhDaSecao(item.PaginaCodigo);

    /// <summary>
    /// O que vem depois da seção desloca-se só o bastante para abrir lugar ao último item dela: dos
    /// itens e grupos do cliente, o primeiro passa a ser o seguinte ao último básico.
    /// </summary>
    private static int DeslocamentoDoQueVemDepoisDaSecao(
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<GrupoColetadoInput> grupos, IReadOnlyList<DadoColetadoInput> referencia)
    {
        int teto = referencia.Count == 0 ? -1 : referencia.Max(static r => r.Ordem.GetValueOrDefault());
        int primeiro = enviados.Where(i => i is not null && !Dados.Contains(i.DadoCodigo)).Select(static i => i.Ordem)
            .Concat(grupos.Where(static g => g is not null).Select(static g => g.Ordem))
            .OfType<int>()
            .DefaultIfEmpty(int.MaxValue).Min();
        return primeiro <= teto ? teto + 1 - primeiro : 0;
    }

    /// <summary>
    /// O item básico enviado vale pelo da referência, que já tem a ordem e o rótulo do conjunto; o
    /// omitido entra por ela. O enviado sem ordem segue como veio, para a ausência ser recusada na leitura
    /// em vez de coberta pela ordem da referência.
    /// </summary>
    private static IReadOnlyList<DadoColetadoInput> ItensMesclados(
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<DadoColetadoInput> referencia, int deslocamento)
    {
        Dictionary<string, DadoColetadoInput> basicos = referencia.ToDictionary(static r => r.DadoCodigo, StringComparer.Ordinal);
        HashSet<string> enviadosBasicos = new(enviados.Where(static i => i is not null && Dados.Contains(i.DadoCodigo)).Select(static i => i.DadoCodigo), StringComparer.Ordinal);
        return
        [
            .. enviados.Select(i => ItemMesclado(i, basicos, deslocamento)),
            .. referencia.Where(r => !enviadosBasicos.Contains(r.DadoCodigo)),
        ];
    }

    private static DadoColetadoInput ItemMesclado(DadoColetadoInput? enviado, Dictionary<string, DadoColetadoInput> basicos, int deslocamento)
    {
        if (enviado is null)
        {
            return enviado!;
        }

        if (Dados.Contains(enviado.DadoCodigo))
        {
            return enviado.Ordem is null ? enviado : ItemBasicoMesclado(enviado, basicos);
        }

        return enviado with { Ordem = enviado.Ordem + deslocamento };
    }

    private static DadoColetadoInput ItemBasicoMesclado(DadoColetadoInput enviado, Dictionary<string, DadoColetadoInput> basicos)
    {
        DadoColetadoInput referencia = basicos.GetValueOrDefault(enviado.DadoCodigo) ?? enviado;
        return enviado.DadoCodigo == ItemComOpcoesConfiguraveis && enviado.Regras is not null
            ? referencia with { Regras = referencia.Regras! with { Restricoes = enviado.Regras.Restricoes } }
            : referencia;
    }

    /// <summary>
    /// Mescla as páginas enviadas com a seção de <paramref name="referencia"/>: a seção que falta
    /// entra, e as páginas do cliente sobem uma posição só quando alguma colide com a ordem dela. A
    /// seção enviada é igual à referência.
    /// </summary>
    public static (IReadOnlyList<PaginaDoFormularioInput> Paginas, List<FieldError> Erros) MesclarPaginas(
        IReadOnlyList<PaginaDoFormularioInput> enviadas, PaginaDoFormularioInput referencia)
    {
        ArgumentNullException.ThrowIfNull(enviadas);
        ArgumentNullException.ThrowIfNull(referencia);

        int indice = enviadas.ToList().FindIndex(static e => e is not null && EhDaSecao(e.Codigo));
        return indice >= 0
            ? (enviadas, RecusasDaSecaoEnviada(enviadas[indice], indice, referencia))
            : (PaginasComASecao(enviadas, referencia), []);
    }

    private static List<FieldError> RecusasDaSecaoEnviada(PaginaDoFormularioInput enviada, int indice, PaginaDoFormularioInput referencia) =>
        MesmaSecao(enviada, referencia)
            ? []
            :
            [
                new($"{EstruturaFormulario.CaminhoDasPaginas}[{indice}]", new DomainError(
                    EstruturaFormularioErrorCodes.SecaoReservadaAlterada,
                    $"A seção {CodigoDaSecao} é a dos dados básicos do candidato e não pode ser alterada.")),
            ];

    private static IReadOnlyList<PaginaDoFormularioInput> PaginasComASecao(IReadOnlyList<PaginaDoFormularioInput> enviadas, PaginaDoFormularioInput referencia)
    {
        bool colide = enviadas.Any(e => e is not null && e.Ordem <= referencia.Ordem);
        return [.. enviadas.Select(e => colide && e is not null ? e with { Ordem = e.Ordem + 1 } : e!), referencia];
    }

    private static bool EhDaSecao(string? paginaCodigo) => string.Equals(paginaCodigo, CodigoDaSecao, StringComparison.Ordinal);

    private static bool MesmaSecao(PaginaDoFormularioInput enviada, PaginaDoFormularioInput referencia) =>
        enviada.Ordem == referencia.Ordem
        && string.Equals(enviada.Tipo, referencia.Tipo, StringComparison.Ordinal)
        && string.IsNullOrWhiteSpace(enviada.Bloco)
        && MesmaApresentacao(enviada.Apresentacao, referencia.Apresentacao)
        && enviada.Exibicao is not { Count: > 0 };

    private static bool MesmaApresentacao(ApresentacaoDaPaginaInput? enviada, ApresentacaoDaPaginaInput? referencia) =>
        string.Equals(enviada?.Titulo?.Trim(), referencia?.Titulo, StringComparison.Ordinal)
        && string.Equals(FormaDoItem.TextoOpcional(enviada?.Descricao), referencia?.Descricao, StringComparison.Ordinal)
        && string.Equals(FormaDoItem.TextoOpcional(enviada?.Aviso), referencia?.Aviso, StringComparison.Ordinal);

    private static FieldError SecaoReservada(string campo) =>
        new(campo, new DomainError(
            EstruturaFormularioErrorCodes.SecaoReservada,
            $"A seção {CodigoDaSecao} é reservada aos dados básicos do candidato."));

    private static List<DadoColetadoInput> MontarItens()
    {
        List<DadoColetadoInput> itens =
        [
            .. Identificacao(), .. DocumentoDeIdentificacaoDaInscricao.Itens.Take(1),
            Item(CinNumero, "Número da CIN", CampoDeTexto, Quando(ItemComOpcoesConfiguraveis, Operador.Igual.Codigo(), "CIN"), obrigatoriedade: TipoObrigatoriedade.Nunca.Codigo()),
            .. DocumentoDeIdentificacaoDaInscricao.Itens.Skip(1), .. Nascimento(), .. Filiacao(), .. Caracterizacao(), .. ContatoEResidencia(),
        ];

        return [.. itens.Select(static (item, ordem) => item with { Ordem = ordem, PaginaCodigo = CodigoDaSecao })];
    }

    private static DadoColetadoInput[] Identificacao() =>
    [
        Item(Nome, "Nome completo", CampoDeTexto),
        Item(DesejaNomeSocial, "Deseja usar nome social?", TipoDeCampo.SimOuNao.Codigo()),
        Item(NomeSocial, "Nome social", CampoDeTexto, Quando(DesejaNomeSocial, Operador.Igual.Codigo(), true), ajuda: AjudaDoNomeSocial),
        Item(Nacionalidade, "Nacionalidade", CampoDeSelecao),
        Item(Cpf, "CPF", CampoDeTexto),
    ];

    private static DadoColetadoInput[] Nascimento() =>
    [
        Item("DATA_NASCIMENTO", "Data de nascimento", CampoDeData, restricoes: DataPlausivel),
        Item("NATURALIDADE_UF", "UF de nascimento", CampoDeSelecao, QuandoNaoEstrangeiro),
        Item("NATURALIDADE_MUNICIPIO", "Município de nascimento", TipoDeCampo.Municipio.Codigo(), QuandoNaoEstrangeiro,
            [new RestricaoValorInput(TipoRestricaoValor.MunicipiosDaUf.Codigo(), Dados: ["NATURALIDADE_UF"])]),
    ];

    private static DadoColetadoInput[] Filiacao() =>
    [
        Item("NOME_MAE", "Nome da mãe", CampoDeTexto),
        Item("NOME_PAI", "Nome do pai", CampoDeTexto, obrigatoriedade: TipoObrigatoriedade.Nunca.Codigo()),
    ];

    private static DadoColetadoInput[] Caracterizacao() =>
    [
        Item("ESTADO_CIVIL", "Estado civil", CampoDeSelecao),
        Item("SEXO", "Sexo biológico", CampoDeSelecao),
        Item("SEXO_CIVIL", "Sexo civil", CampoDeSelecao),
        Item("IDENTIDADE_GENERO", "Identidade de gênero", CampoDeSelecao),
        Item("ORIENTACAO_SEXUAL", "Orientação sexual", CampoDeSelecao),
        Item("COR_RACA", "Cor ou raça", CampoDeSelecao),
    ];

    private static DadoColetadoInput[] ContatoEResidencia() =>
    [
        Item("EMAIL", "E-mail", CampoDeTexto),
        Item("TELEFONE", "Telefone", CampoDeTexto),
        Item(TipoDeLocalidade, "Tipo de localidade", CampoDeSelecao),
        Item("NOME_COMUNIDADE", "Nome da aldeia, comunidade ou quilombo", CampoDeTexto, Quando(TipoDeLocalidade, Operador.AlgumDe.Codigo(), LocalidadesComComunidade)),
        Item("ENDERECO_RESIDENCIAL", "Endereço residencial", TipoDeCampo.Endereco.Codigo()),
    ];

    /// <summary>O item na forma de entrada: sempre obrigatório, salvo a obrigatoriedade dada, e sem ordem nem seção, que o conjunto dá depois.</summary>
    private static DadoColetadoInput Item(
        string dadoCodigo,
        string rotulo,
        string tipoDeCampo,
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? exibicao = null,
        IReadOnlyList<RestricaoValorInput>? restricoes = null,
        string? ajuda = null,
        string? obrigatoriedade = null) =>
        new(
            dadoCodigo,
            0,
            new ApresentacaoDoCampoInput(rotulo, tipoDeCampo, ajuda),
            new RegrasDoCampoInput(new ObrigatoriedadeInput(obrigatoriedade ?? Sempre), exibicao, restricoes));

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Quando(string dado, string operador, object valor) =>
        [[new CondicaoPrecondicaoInput(dado, operador, JsonSerializer.SerializeToElement(valor))]];
}
