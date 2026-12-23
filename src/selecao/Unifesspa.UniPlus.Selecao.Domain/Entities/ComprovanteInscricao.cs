namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O comprovante de uma submissão da <see cref="Inscricao"/> ou do envio de um formulário para uma convocação dela:
/// cópia do que foi enviado, com identificadores avulsos em área cifrada e com o hash de integridade
/// que prova que o comprovante não mudou. O hash é o SHA-256 do JSON canônico do conteúdo
/// (número, instante em microssegundos UTC, oferta, respostas, derivados, grupos, aceites, documentos e, quando a
/// versão deriva a modalidade, as modalidades em que o candidato concorre; e, quando a inscrição
/// declara a 2ª opção de curso, a oferta dela e as modalidades dela; e, no envio para uma convocação, a convocação, o
/// formulário, a versão do edital da chamada, a modalidade e, quando havia, a resposta sobre o vínculo ativo que o envio
/// usou); qualquer um o recalcula, e não é um código de autenticação.
/// </summary>
/// <remarks>
/// <para>
/// Implementa <see cref="IForensicEntity"/> per ADR-0063: append-only, NÃO herda
/// <see cref="Kernel.Domain.Entities.EntityBase"/> e não carrega soft-delete. Uma correção gera um
/// comprovante NOVO; o anterior nunca muda.
/// </para>
/// <para>
/// Os valores identificadores e de cifra individual ficam fora do hash e
/// do JSON em claro: um valor de poucas opções, hasheado junto do conteúdo, seria recuperável por
/// tentativa. Vão à parte em <see cref="RespostasSensiveis"/>, cifradas pelo repositório. O AES-GCM
/// garante que o conteúdo cifrado não foi alterado, mas não a que comprovante ele pertence: o HMAC de id e
/// valores, em <see cref="SensiveisHmac"/>, prende um ao outro. O hash cobre os códigos dos dados
/// sensíveis, nunca os valores, para que apagar as colunas deles seja detectado.
/// </para>
/// <para>
/// O número de documento de cada ocorrência de grupo vai à mesma área, sob o <see cref="CodigoDoDadoNaOcorrencia"/> dela.
/// </para>
/// </remarks>
public sealed class ComprovanteInscricao : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid InscricaoId { get; private init; }

    public string NumeroInscricao { get; private init; } = string.Empty;

    public DateTimeOffset Instante { get; private init; }

    public string HashIntegridade { get; private init; } = string.Empty;

    /// <summary>A oferta de curso da 1ª opção.</summary>
    public Guid? OfertaCursoId { get; private init; }

    /// <summary>A oferta de curso da 2ª opção; nula quando a inscrição não a declarou nesta submissão.</summary>
    public Guid? OfertaCursoSegundaOpcaoId { get; private init; }

    /// <summary>A oferta indicada para a lista de espera; nula quando não há participação.</summary>
    public Guid? OfertaCursoListaDeEsperaId { get; private init; }

    /// <summary>Respostas em claro no momento da submissão; identificadores e dados de cifra individual ficam à parte.</summary>
    public IReadOnlyDictionary<string, JsonElement> Respostas { get; private init; } =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    /// <summary>O que o sistema derivou das respostas nesta submissão.</summary>
    public IReadOnlyDictionary<string, JsonElement> Derivados { get; private init; } =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    /// <summary>As ocorrências de grupo repetível, sem identificadores nem dados de cifra individual.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Grupos { get; private init; } =
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal);

    public IReadOnlyList<AceiteDeTermo> Aceites { get; private init; } = [];

    /// <summary>
    /// As exigências documentais da inscrição neste envio, com a situação, a consequência escrita e, de cada
    /// arquivo, o SHA-256, o tamanho e o formato — nunca o nome nem o local de armazenamento (UNI-REQ-0029).
    /// </summary>
    public IReadOnlyList<DocumentoDoComprovante> Documentos { get; private init; } = [];

    /// <summary>
    /// As respostas identificadoras e de cifra individual desta submissão, em claro só em memória: o repositório as cifra
    /// ao gravar (<see cref="SensiveisCifrados"/>) e as devolve ao ler. O hash cobre apenas os códigos, que no dado de
    /// ocorrência são os de <see cref="CodigoDoDadoNaOcorrencia"/>.
    /// </summary>
    public IReadOnlyDictionary<string, JsonElement> RespostasSensiveis { get; private set; } =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    /// <summary>As respostas da área cifrada como o banco as guarda: cifradas, nulo quando não há.</summary>
    public byte[]? SensiveisCifrados { get; private set; }

    /// <summary>
    /// O HMAC do id deste comprovante e dos valores sensíveis, que prende o conteúdo cifrado a ele: o
    /// conteúdo copiado de outro comprovante não confere.
    /// </summary>
    public byte[]? SensiveisHmac { get; private set; }

    /// <summary>
    /// As modalidades em que o candidato concorre nesta submissão, com o nome congelado na publicação e
    /// a ordem das ofertadas (UNI-REQ-0076); nulo quando a versão fixada não deriva a modalidade.
    /// </summary>
    public IReadOnlyList<ModalidadeDeConcorrencia>? Modalidades { get; private init; }

    /// <summary>
    /// As modalidades em que o candidato concorre na 2ª opção, calculadas sobre a distribuição de vagas
    /// da oferta dela; nulo quando não há 2ª opção ou a versão fixada não deriva a modalidade.
    /// </summary>
    public IReadOnlyList<ModalidadeDeConcorrencia>? ModalidadesSegundaOpcao { get; private init; }

    /// <summary>A convocação para a qual o formulário foi enviado; nula no comprovante da inscrição.</summary>
    public Guid? ConvocacaoId { get; private init; }

    /// <summary>O formulário enviado para a convocação; nulo no comprovante da inscrição.</summary>
    public string? FormularioCodigo { get; private init; }

    /// <summary>A versão da configuração fixada pela chamada; nula no comprovante da inscrição.</summary>
    public Guid? VersaoConfiguracaoId { get; private init; }

    /// <summary>A modalidade de vaga em que a pessoa foi convocada; nula no comprovante da inscrição.</summary>
    public string? ModalidadeCodigo { get; private init; }

    public string? ModalidadeNome { get; private init; }

    /// <summary>
    /// A resposta sobre o vínculo ativo de graduação que este envio usou; nula quando não havia resposta, mesmo que ela tenha
    /// chegado depois, e no comprovante da inscrição.
    /// </summary>
    public VinculoVerificado? Vinculo { get; private init; }

    // Construtor de materialização do EF Core.
    private ComprovanteInscricao() { }

    private ComprovanteInscricao(PreenchimentoDoCandidato preenchimento, ConvocacaoDoComprovante? convocacao)
    {
        OfertaCursoId = preenchimento.Opcoes.Primeira;
        OfertaCursoSegundaOpcaoId = preenchimento.Opcoes.Segunda;
        OfertaCursoListaDeEsperaId = preenchimento.Opcoes.ListaDeEspera;
        Respostas = preenchimento.Respostas;
        Grupos = preenchimento.Grupos;
        Aceites = preenchimento.Aceites;
        RespostasSensiveis = preenchimento.RespostasSensiveis;
        ConvocacaoId = convocacao?.ConvocacaoId;
        FormularioCodigo = convocacao?.FormularioCodigo;
        VersaoConfiguracaoId = convocacao?.VersaoConfiguracaoId;
        ModalidadeCodigo = convocacao?.Modalidade.Codigo;
        ModalidadeNome = convocacao?.Modalidade.Nome;
        Vinculo = convocacao?.Vinculo;
    }

    public static ComprovanteInscricao Emitir(Guid inscricaoId, string numeroInscricao, DateTimeOffset instante,
        PreenchimentoDoCandidato preenchimento, IReadOnlyDictionary<string, JsonElement> derivados,
        IReadOnlyList<DocumentoDoComprovante> documentos, ModalidadesDoEnvio modalidades)
    {
        ArgumentNullException.ThrowIfNull(modalidades);

        ConteudoDoComprovante enviado = Reunir(numeroInscricao, instante, preenchimento, derivados, documentos);
        return Criar(inscricaoId, enviado with { Modalidades = modalidades });
    }

    /// <summary>
    /// O comprovante do envio de um formulário para uma convocação. Não tem as modalidades de concorrência: a modalidade é a da
    /// convocação.
    /// </summary>
    public static ComprovanteInscricao EmitirDaConvocacao(Guid inscricaoId, string numeroInscricao, DateTimeOffset instante,
        PreenchimentoDoCandidato preenchimento, IReadOnlyDictionary<string, JsonElement> derivados,
        IReadOnlyList<DocumentoDoComprovante> documentos, ConvocacaoDoComprovante convocacao)
    {
        ArgumentNullException.ThrowIfNull(convocacao);
        ArgumentException.ThrowIfNullOrWhiteSpace(convocacao.FormularioCodigo, nameof(convocacao));

        ConteudoDoComprovante enviado = Reunir(numeroInscricao, instante, preenchimento, derivados, documentos);
        return Criar(inscricaoId, enviado with { Convocacao = convocacao });
    }

    private static ConteudoDoComprovante Reunir(string numeroInscricao, DateTimeOffset instante,
        PreenchimentoDoCandidato preenchimento, IReadOnlyDictionary<string, JsonElement> derivados,
        IReadOnlyList<DocumentoDoComprovante> documentos)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(numeroInscricao);
        ArgumentNullException.ThrowIfNull(preenchimento);
        ArgumentNullException.ThrowIfNull(derivados);
        ArgumentNullException.ThrowIfNull(documentos);
        return new(numeroInscricao, instante, NaFormaGravada(preenchimento), NaFormaGravada(derivados), documentos,
            ModalidadesDoEnvio.DoComprovante(null, null), Convocacao: null);
    }

    private static PreenchimentoDoCandidato NaFormaGravada(PreenchimentoDoCandidato preenchimento) =>
        PreenchimentoDoCandidato.Criar(preenchimento.Opcoes, NaFormaGravada(preenchimento.Respostas),
            preenchimento.Grupos.ToDictionary(static g => g.Key, static g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)
                [.. g.Value.Select(static o => o with { Respostas = NaFormaGravada(o.Respostas) })], StringComparer.Ordinal),
            preenchimento.Aceites).ComRespostasSensiveis(NaFormaGravada(preenchimento.RespostasSensiveis));

    private static ComprovanteInscricao Criar(Guid inscricaoId, ConteudoDoComprovante conteudo) =>
        new(conteudo.Preenchimento, conteudo.Convocacao)
        {
            InscricaoId = inscricaoId,
            NumeroInscricao = conteudo.NumeroInscricao,
            Instante = conteudo.Instante,
            HashIntegridade = HashDoConteudo(conteudo),
            Derivados = conteudo.Derivados,
            Documentos = conteudo.Documentos,
            Modalidades = conteudo.Modalidades.Primeira.Derivada ? conteudo.Modalidades.Primeira.Itens : null,
            ModalidadesSegundaOpcao = conteudo.Modalidades.Segunda is { Derivada: true } segunda ? segunda.Itens : null,
        };

    /// <summary>Guarda a área cifrada e seu HMAC; só o repositório, ao gravar, chama.</summary>
    public void GuardarSensiveisCifrados(byte[]? cifrados, byte[]? hmac)
    {
        SensiveisCifrados = cifrados;
        SensiveisHmac = hmac;
    }

    /// <summary>Devolve as respostas de cifra individual decifradas; só o repositório, ao ler, chama.</summary>
    public void RestaurarSensiveis(IReadOnlyDictionary<string, JsonElement> decifradas)
    {
        ArgumentNullException.ThrowIfNull(decifradas);
        RespostasSensiveis = decifradas;
    }

    /// <summary>As respostas em claro e as de fora de grupo restauradas da área cifrada.</summary>
    public IReadOnlyDictionary<string, JsonElement> TodasAsRespostas() =>
        Juntar(Respostas, RespostasSensiveis.Where(static r => !CodigoDoDadoNaOcorrencia.EhDeOcorrencia(r.Key)));

    /// <summary>As respostas em claro e, da área cifrada, apenas as de cifra individual.</summary>
    public IReadOnlyDictionary<string, JsonElement> RespostasDaUnidade() =>
        Juntar(Respostas, RespostasSensiveis.Where(static r => DefinicaoDaResposta.EhDadoComCifraIndividual(r.Key)));

    /// <summary>Os números de documento das ocorrências de grupo restaurados da área cifrada, que só o dono recebe.</summary>
    public IReadOnlyDictionary<CodigoDoDadoNaOcorrencia, JsonElement> NumerosDeDocumentoDasOcorrencias() =>
        RespostasSensiveis.Where(static r => CodigoDoDadoNaOcorrencia.EhDeOcorrencia(r.Key))
            .ToDictionary(static r => CodigoDoDadoNaOcorrencia.Ler(r.Key), static r => r.Value);

    /// <summary>Os grupos como o dono os lê: cada número de documento de volta na ocorrência em que foi informado.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> GruposComNumerosDeDocumento()
    {
        ILookup<(string, string), KeyValuePair<string, JsonElement>> numeros = NumerosDeDocumentoDasOcorrencias()
            .ToLookup(static n => (n.Key.Grupo, n.Key.OcorrenciaId), static n => KeyValuePair.Create(n.Key.Dado, n.Value));
        return Grupos.ToDictionary(static g => g.Key, g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)
            [.. g.Value.Select(o => o with { Respostas = Juntar(o.Respostas, numeros[(g.Key, o.Id)]) })], StringComparer.Ordinal);
    }

    private static Dictionary<string, JsonElement> Juntar(
        IReadOnlyDictionary<string, JsonElement> emClaro, IEnumerable<KeyValuePair<string, JsonElement>> cifradas) =>
        emClaro.Concat(cifradas).ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);

    /// <summary>Recalcula o hash a partir do conteúdo, como faria quem audita o comprovante.</summary>
    public bool IntegridadeConfere() =>
        string.Equals(HashIntegridade, HashDoConteudo(ConteudoGravado()), StringComparison.Ordinal);

    private ConteudoDoComprovante ConteudoGravado() => new(
        NumeroInscricao, Instante,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(OfertaCursoId, OfertaCursoSegundaOpcaoId, OfertaCursoListaDeEsperaId),
            Respostas, Grupos, Aceites).ComRespostasSensiveis(RespostasSensiveis),
        Derivados, Documentos, ModalidadesDoEnvio.DoComprovante(Modalidades, ModalidadesSegundaOpcao), ConvocacaoGravada());

    private ConvocacaoDoComprovante? ConvocacaoGravada() => ConvocacaoId is { } convocacaoId
        ? new(convocacaoId, FormularioCodigo!, VersaoConfiguracaoId!.Value, new(ModalidadeCodigo!, ModalidadeNome!), Vinculo)
        : null;

    /// <summary>
    /// O banco guarda o número do JSON em forma decimal, sem expoente (<c>1e3</c> volta como <c>1000</c>). O
    /// comprovante adota essa forma antes do hash, para que o hash recalculado do que foi gravado seja o mesmo.
    /// </summary>
    private static Dictionary<string, JsonElement> NaFormaGravada(IReadOnlyDictionary<string, JsonElement>? valores) =>
        (valores ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal))
            .ToDictionary(static v => v.Key, static v => NaFormaGravada(v.Value), StringComparer.Ordinal);

    private static JsonElement NaFormaGravada(JsonElement valor)
    {
        using MemoryStream destino = new();
        using (Utf8JsonWriter escritor = new(destino))
        {
            Escrever(valor, escritor);
        }

        using JsonDocument documento = JsonDocument.Parse(destino.ToArray());
        return documento.RootElement.Clone();
    }

    private static void Escrever(JsonElement valor, Utf8JsonWriter escritor)
    {
        if (valor.ValueKind == JsonValueKind.Object) EscreverObjeto(valor, escritor);
        else if (valor.ValueKind == JsonValueKind.Array) EscreverLista(valor, escritor);
        else if (valor.ValueKind == JsonValueKind.Number && valor.TryGetDecimal(out decimal numero)) escritor.WriteNumberValue(numero);
        else valor.WriteTo(escritor);
    }

    private static void EscreverObjeto(JsonElement objeto, Utf8JsonWriter escritor)
    {
        escritor.WriteStartObject();
        foreach (JsonProperty propriedade in objeto.EnumerateObject())
        {
            escritor.WritePropertyName(propriedade.Name);
            Escrever(propriedade.Value, escritor);
        }

        escritor.WriteEndObject();
    }

    private static void EscreverLista(JsonElement lista, Utf8JsonWriter escritor)
    {
        escritor.WriteStartArray();
        foreach (JsonElement item in lista.EnumerateArray())
        {
            Escrever(item, escritor);
        }

        escritor.WriteEndArray();
    }

    private static string HashDoConteudo(ConteudoDoComprovante enviado)
    {
        JsonObject conteudo = new()
        {
            ["numeroInscricao"] = enviado.NumeroInscricao,
            ["instante"] = HashCanonicalComputer.SerializeInstantCanonical(enviado.Instante),
            ["ofertaCursoId"] = enviado.Preenchimento.Opcoes.Primeira?.ToString(),
            ["respostas"] = Nodo(enviado.Preenchimento.Respostas),
            ["derivados"] = Nodo(enviado.Derivados),
            ["grupos"] = Nodo(enviado.Preenchimento.Grupos),
            ["aceites"] = Nodo(enviado.Preenchimento.Aceites),
        };
        AcrescentarDocumentosEModalidades(conteudo, enviado.Documentos, enviado.Modalidades);
        AcrescentarOpcoesESensiveis(conteudo, enviado.Preenchimento);
        AcrescentarConvocacao(conteudo, enviado.Convocacao);
        return HashCanonicalComputer.ComputeSha256Hex(HashCanonicalComputer.ComputeSnapshotBytes(conteudo));
    }

    private static void AcrescentarDocumentosEModalidades(JsonObject conteudo,
        IReadOnlyList<DocumentoDoComprovante> documentos, ModalidadesDoEnvio modalidades)
    {
        if (documentos.Count > 0) conteudo["documentos"] = Nodo(documentos);
        if (modalidades.Primeira.Derivada) conteudo["modalidades"] = Nodo(modalidades.Primeira.Itens);
        if (modalidades.Segunda is { Derivada: true } segunda) conteudo["modalidadesSegundaOpcao"] = Nodo(segunda.Itens);
    }

    private static void AcrescentarOpcoesESensiveis(JsonObject conteudo, PreenchimentoDoCandidato preenchimento)
    {
        if (preenchimento.Opcoes.Segunda is { } segunda) conteudo["ofertaCursoSegundaOpcaoId"] = segunda.ToString();
        if (preenchimento.Opcoes.ListaDeEspera is { } espera) conteudo["ofertaCursoListaDeEsperaId"] = espera.ToString();
        string[] codigos = [.. preenchimento.RespostasSensiveis.Keys.Order(StringComparer.Ordinal)];
        if (codigos.Length > 0) conteudo["sensiveis"] = Nodo(codigos);
    }

    // Sem convocação, nada entra: o hash dos comprovantes da inscrição já emitidos continua o mesmo.
    private static void AcrescentarConvocacao(JsonObject conteudo, ConvocacaoDoComprovante? convocacao)
    {
        if (convocacao is null) return;
        conteudo["convocacao"] = new JsonObject
        {
            ["convocacaoId"] = convocacao.ConvocacaoId.ToString(),
            ["formularioCodigo"] = convocacao.FormularioCodigo,
            ["versaoConfiguracaoId"] = convocacao.VersaoConfiguracaoId.ToString(),
            ["modalidadeCodigo"] = convocacao.Modalidade.Codigo,
            ["modalidadeNome"] = convocacao.Modalidade.Nome,
        };
        AcrescentarVinculo(conteudo, convocacao.Vinculo);
    }

    // Sem resposta, nada entra: o hash dos comprovantes de convocação já emitidos continua o mesmo.
    private static void AcrescentarVinculo(JsonObject conteudo, VinculoVerificado? vinculo)
    {
        if (vinculo is null) return;
        conteudo["vinculo"] = new JsonObject
        {
            ["possuiVinculo"] = vinculo.PossuiVinculo,
            ["consultadaEm"] = HashCanonicalComputer.SerializeInstantCanonical(vinculo.ConsultadaEm),
        };
    }

    private static JsonNode? Nodo<T>(T valor) => JsonSerializer.SerializeToNode(valor, HashCanonicalComputer.CanonicalOptions);

    /// <summary>O que o hash cobre, seja no comprovante que se emite, seja no relido do banco.</summary>
    private sealed record ConteudoDoComprovante(
        string NumeroInscricao,
        DateTimeOffset Instante,
        PreenchimentoDoCandidato Preenchimento,
        IReadOnlyDictionary<string, JsonElement> Derivados,
        IReadOnlyList<DocumentoDoComprovante> Documentos,
        ModalidadesDoEnvio Modalidades,
        ConvocacaoDoComprovante? Convocacao);
}
