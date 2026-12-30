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
/// e herdarem do catálogo o formato e a origem dos valores. Os itens básicos e a seção reservada são definidos pelo código.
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

    /// <summary>O e-mail de contato do candidato, o endereço para onde vão os avisos sobre a inscrição dele.</summary>
    public const string Email = "EMAIL";

    /// <summary>O dado é o CPF: pelo código do dado ou pelo formato de CPF do texto.</summary>
    public static bool EhCpf(string dadoCodigo, string? formato) =>
        string.Equals(dadoCodigo, Cpf, StringComparison.Ordinal)
        || string.Equals(formato, FormatoTexto.Cpf.Codigo(), StringComparison.Ordinal);

    /// <summary>
    /// O formato com que a resposta do dado é conferida. O nome civil vem do login e se confere pela
    /// igualdade com ele, não por formato: o formato congelado num formulário publicado não o alcança.
    /// </summary>
    public static string? FormatoDaResposta(string dadoCodigo, string? formato) =>
        string.Equals(dadoCodigo, Nome, StringComparison.Ordinal) ? null : formato;

    /// <summary>
    /// Na inscrição, as orientações sobre nome social acompanham as regras, inclusive nos formulários
    /// já publicados; nos demais campos e formulários, vale a ajuda gravada.
    /// </summary>
    public static string? AjudaDoCampo(DeclaracaoDoFormulario declaracao, string dadoCodigo, string? ajuda) =>
        declaracao.ServeAFaseDeInscricao ? dadoCodigo switch
        {
            NomeSocial => AjudaDoNomeSocial,
            DesejaNomeSocial => AjudaDaPerguntaDoNomeSocial,
            _ => ajuda,
        } : ajuda;

    /// <summary>A orientação para responder Sim à pergunta de nome social na inscrição, quando aplicável.</summary>
    public static string? AjudaDaOpcaoSim(DeclaracaoDoFormulario declaracao, string dadoCodigo) =>
        declaracao.ServeAFaseDeInscricao && string.Equals(dadoCodigo, DesejaNomeSocial, StringComparison.Ordinal)
            ? AjudaDaOpcaoSimDoNomeSocial
            : null;

    private const string Nacionalidade = "NACIONALIDADE";
    private const string Estrangeiro = "ESTRANGEIRO";
    private const string TipoDeLocalidade = "TIPO_ENDERECO";

    private const string AjudaDoNomeSocial =
        "Vem da sua conta e não pode ser alterado aqui. Para cadastrar ou alterar, salve a inscrição, acesse Meu perfil no menu da sua conta e depois volte para concluir.";

    private const string AjudaDaPerguntaDoNomeSocial =
        "Nome social é o nome pelo qual a pessoa travesti ou transexual se identifica e é reconhecida socialmente (Decreto nº 8.727/2016). Não é apelido. Selecione “Não” se esse não for o seu caso.";

    private const string AjudaDaOpcaoSimDoNomeSocial =
        "Confirmo que sou uma pessoa travesti ou transexual, identificada e reconhecida socialmente assim.";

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

    /// <summary>O documento de identificação do candidato.</summary>
    public const string DocumentoDeIdentificacao = "DOCUMENTO_IDENTIFICACAO";

    /// <summary>Os códigos dos dados do conjunto básico.</summary>
    public static IReadOnlySet<string> Dados { get; } = Itens.Select(static i => i.DadoCodigo).ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Remove do gravado os itens e grupos da seção reservada, todos os itens básicos e a página da seção.
    /// Acrescenta os itens e a seção do código e desloca o conteúdo seguinte apenas se houver colisão, sem recusa.
    /// Repetir a operação produz o mesmo conteúdo.</summary>
    public static (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, IReadOnlyList<PaginaDoFormularioInput> Paginas) CompletarComOConjuntoAtual(
        IReadOnlyList<DadoColetadoInput> itens, IReadOnlyList<GrupoColetadoInput> grupos, IReadOnlyList<PaginaDoFormularioInput> paginas)
    {
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(paginas);
        IReadOnlyList<DadoColetadoInput> itensDoCliente = [.. itens.Where(i => i is not null && !Dados.Contains(i.DadoCodigo) && !EhDaSecao(i.PaginaCodigo))];
        IReadOnlyList<GrupoColetadoInput> gruposDoCliente = [.. grupos.Where(g => g is not null && !EhDaSecao(g.PaginaCodigo))];
        IReadOnlyList<PaginaDoFormularioInput> paginasDoCliente = [.. paginas.Where(p => p is not null && !EhDaSecao(p.Codigo))];
        (IReadOnlyList<DadoColetadoInput> completos, IReadOnlyList<GrupoColetadoInput> gruposCompletos, _) = MesclarItens(itensDoCliente, gruposDoCliente);
        (IReadOnlyList<PaginaDoFormularioInput> paginasCompletas, _) = MesclarPaginas(paginasDoCliente);
        return ([.. completos.OrderBy(static i => i.Ordem)], [.. gruposCompletos.OrderBy(static g => g.Ordem)],
            [.. paginasCompletas.OrderBy(static p => p.Ordem)]);
    }

    /// <summary>
    /// Mescla os itens enviados com os do conjunto básico: os itens e grupos do cliente sobem
    /// somente quando sua ordem colide com a da seção. Recusa o item básico que difere do conjunto,
    /// e o item ou o grupo do cliente na seção reservada.
    /// </summary>
    public static (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, List<FieldError> Erros) MesclarItens(
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<GrupoColetadoInput> grupos)
        => MesclarItens(enviados, grupos, []);

    /// <summary>Mescla os itens aceitando também a repetição dos itens básicos gravados.</summary>
    public static (IReadOnlyList<DadoColetadoInput> Itens, IReadOnlyList<GrupoColetadoInput> Grupos, List<FieldError> Erros) MesclarItens(
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<GrupoColetadoInput> grupos, IReadOnlyList<DadoColetadoInput> gravados)
    {
        ArgumentNullException.ThrowIfNull(enviados);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(gravados);

        int deslocamento = DeslocamentoDoQueVemDepoisDaSecao(enviados, grupos, Itens);
        List<FieldError> erros = [.. RepeticaoDoItemBasico.Conferir(enviados, Itens, gravados), .. RecusasDoClienteNaSecaoReservada(enviados, grupos)];
        IReadOnlyList<GrupoColetadoInput> gruposMesclados = [.. grupos.Select(g => g is null ? g! : g with { Ordem = g.Ordem + deslocamento })];
        return (ItensMesclados(enviados, Itens, deslocamento), gruposMesclados, erros);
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
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<GrupoColetadoInput> grupos, IReadOnlyList<DadoColetadoInput> doConjunto)
    {
        int teto = doConjunto.Count == 0 ? -1 : doConjunto.Max(static r => r.Ordem.GetValueOrDefault());
        int primeiro = enviados.Where(i => i is not null && !Dados.Contains(i.DadoCodigo)).Select(static i => i.Ordem)
            .Concat(grupos.Where(static g => g is not null).Select(static g => g.Ordem))
            .OfType<int>()
            .DefaultIfEmpty(int.MaxValue).Min();
        return primeiro <= teto ? teto + 1 - primeiro : 0;
    }

    /// <summary>
    /// O item básico enviado ou omitido usa o item do código. O enviado sem ordem segue como veio,
    /// para a ausência ser recusada na leitura.
    /// </summary>
    private static IReadOnlyList<DadoColetadoInput> ItensMesclados(
        IReadOnlyList<DadoColetadoInput> enviados, IReadOnlyList<DadoColetadoInput> doConjunto, int deslocamento)
    {
        Dictionary<string, DadoColetadoInput> basicos = doConjunto.ToDictionary(static r => r.DadoCodigo, StringComparer.Ordinal);
        HashSet<string> enviadosBasicos = new(enviados.Where(static i => i is not null && Dados.Contains(i.DadoCodigo)).Select(static i => i.DadoCodigo), StringComparer.Ordinal);
        return
        [
            .. enviados.Select(i => ItemMesclado(i, basicos, deslocamento)),
            .. doConjunto.Where(r => !enviadosBasicos.Contains(r.DadoCodigo)),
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

    private static DadoColetadoInput ItemBasicoMesclado(DadoColetadoInput enviado, Dictionary<string, DadoColetadoInput> basicos) =>
        basicos.GetValueOrDefault(enviado.DadoCodigo) ?? enviado;

    /// <summary>
    /// Mescla as páginas enviadas com a seção do conjunto básico: a seção que falta
    /// entra, e as páginas do cliente sobem uma posição só quando alguma colide com a ordem dela. A
    /// seção enviada deve ser igual à seção do código.
    /// </summary>
    public static (IReadOnlyList<PaginaDoFormularioInput> Paginas, List<FieldError> Erros) MesclarPaginas(
        IReadOnlyList<PaginaDoFormularioInput> enviadas)
    {
        ArgumentNullException.ThrowIfNull(enviadas);

        int indice = enviadas.ToList().FindIndex(static e => e is not null && EhDaSecao(e.Codigo));
        return indice >= 0
            ? (enviadas, RecusasDaSecaoEnviada(enviadas[indice], indice, Secao))
            : (PaginasComASecao(enviadas, Secao), []);
    }

    private static List<FieldError> RecusasDaSecaoEnviada(PaginaDoFormularioInput enviada, int indice, PaginaDoFormularioInput doConjunto) =>
        MesmaSecao(enviada, doConjunto)
            ? []
            :
            [
                new($"{EstruturaFormulario.CaminhoDasPaginas}[{indice}]", new DomainError(
                    EstruturaFormularioErrorCodes.SecaoReservadaAlterada,
                    $"A seção {CodigoDaSecao} é a dos dados básicos do candidato e não pode ser alterada.")),
            ];

    private static IReadOnlyList<PaginaDoFormularioInput> PaginasComASecao(IReadOnlyList<PaginaDoFormularioInput> enviadas, PaginaDoFormularioInput doConjunto)
    {
        bool colide = enviadas.Any(e => e is not null && FormaDaPagina.OrdemTemFormaValida(e.Ordem) && e.Ordem <= doConjunto.Ordem);
        return [.. enviadas.Select(e => colide && e is not null && FormaDaPagina.OrdemTemFormaValida(e.Ordem) ? e with { Ordem = e.Ordem + 1 } : e!), doConjunto];
    }

    private static bool EhDaSecao(string? paginaCodigo) => string.Equals(paginaCodigo, CodigoDaSecao, StringComparison.Ordinal);

    private static bool MesmaSecao(PaginaDoFormularioInput enviada, PaginaDoFormularioInput doConjunto) =>
        enviada.Ordem == doConjunto.Ordem
        && string.Equals(enviada.Tipo, doConjunto.Tipo, StringComparison.Ordinal)
        && string.IsNullOrWhiteSpace(enviada.Bloco)
        && MesmaApresentacao(enviada.Apresentacao, doConjunto.Apresentacao)
        && enviada.Exibicao is not { Count: > 0 };

    private static bool MesmaApresentacao(ApresentacaoDaPaginaInput? enviada, ApresentacaoDaPaginaInput? doConjunto) =>
        string.Equals(enviada?.Titulo?.Trim(), doConjunto?.Titulo, StringComparison.Ordinal)
        && string.Equals(FormaDoItem.TextoOpcional(enviada?.Descricao), doConjunto?.Descricao, StringComparison.Ordinal)
        && string.Equals(FormaDoItem.TextoOpcional(enviada?.Aviso), doConjunto?.Aviso, StringComparison.Ordinal);

    private static FieldError SecaoReservada(string campo) =>
        new(campo, new DomainError(
            EstruturaFormularioErrorCodes.SecaoReservada,
            $"A seção {CodigoDaSecao} é reservada aos dados básicos do candidato."));

    private static List<DadoColetadoInput> MontarItens()
    {
        List<DadoColetadoInput> itens =
        [
            .. Identificacao(), .. DocumentoDeIdentificacaoDaInscricao.Itens.Take(1),
            Item(CinNumero, "Número da CIN", CampoDeTexto, Quando(DocumentoDeIdentificacao, Operador.Igual.Codigo(), "CIN"), obrigatoriedade: TipoObrigatoriedade.Nunca.Codigo()),
            .. DocumentoDeIdentificacaoDaInscricao.Itens.Skip(1), .. Naturalidade(), .. Filiacao(), .. Caracterizacao(), .. ContatoEResidencia(),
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
        Item("DATA_NASCIMENTO", "Data de nascimento", CampoDeData, restricoes: DataPlausivel),
    ];

    private static DadoColetadoInput[] Naturalidade() =>
    [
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
        Item(Email, "E-mail", CampoDeTexto),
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
