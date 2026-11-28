namespace Unifesspa.UniPlus.Kernel.Domain.Enderecos;

using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Endereço estruturado como referência ao módulo <c>Geo</c> via CEP, com
/// display cache (snapshot) — ADR-0096. Value object compartilhado pelas
/// entidades institucionais com localização física (<c>Campus</c>,
/// <c>LocalOferta</c>, <c>Instituicao</c>), espelhando o padrão de referência
/// fraca já consolidado para a cidade (<see cref="ReferenciaCidadeGeo"/>,
/// ADR-0090): o backend <strong>não</strong> consulta o Geo e confia no
/// snapshot + <see cref="NivelResolucao"/> compostos pelo frontend a partir de
/// <c>GET /api/cep/{cep}</c>.
/// </summary>
/// <remarks>
/// <para>O <see cref="Cep"/> é a âncora de presença: um endereço só existe se há
/// CEP. Como o CEP sempre resolve ao menos à cidade, o trio de cidade do snapshot
/// (<see cref="CidadeCodigoIbge"/>/<see cref="CidadeNome"/>/<see cref="CidadeUf"/>),
/// o <see cref="NivelResolucao"/> e a <see cref="Origem"/> são obrigatórios.
/// Logradouro, número, complemento, bairro, distrito e coordenada são opcionais —
/// o modelo tolera resolução parcial (<see cref="NivelResolucao"/> raso).</para>
/// <para>A validação é só de <strong>formato</strong> (CEP 8 dígitos; trio de
/// cidade coerente via <see cref="ReferenciaCidadeGeo"/>; nível no vocabulário;
/// faixas de coordenada). A coerência entre o snapshot de cidade do endereço e a
/// referência de cidade da entidade é cross-field — fica a cargo da entidade via
/// <see cref="ValidarCoerencia"/>. Referência fraca: vale só para dado público
/// estável; nunca para invariante de autorização/elegibilidade/financeiro/legal.</para>
/// </remarks>
public sealed record ReferenciaEnderecoGeo
{
    /// <summary>Comprimento exato do CEP (8 dígitos numéricos).</summary>
    public const int CepLength = 8;

    public const int LogradouroMaxLength = 200;
    public const int NumeroMaxLength = 20;
    public const int ComplementoMaxLength = 100;
    public const int BairroMaxLength = 150;
    public const int DistritoMaxLength = 150;

    public const decimal LatitudeMin = -90m;
    public const decimal LatitudeMax = 90m;
    public const decimal LongitudeMin = -180m;
    public const decimal LongitudeMax = 180m;

    /// <summary>CEP (8 dígitos numéricos) — âncora de presença do endereço.</summary>
    public string Cep { get; private set; } = string.Empty;

    public string? Logradouro { get; private set; }
    public string? Numero { get; private set; }
    public string? Complemento { get; private set; }
    public string? Bairro { get; private set; }
    public string? Distrito { get; private set; }

    /// <summary>Código IBGE (7 dígitos) da cidade resolvida pelo CEP.</summary>
    public string CidadeCodigoIbge { get; private set; } = string.Empty;

    /// <summary>Nome da cidade resolvida pelo CEP (display cache).</summary>
    public string CidadeNome { get; private set; } = string.Empty;

    /// <summary>UF da cidade resolvida pelo CEP (display cache).</summary>
    public string CidadeUf { get; private set; } = string.Empty;

    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }

    /// <summary>Até onde o CEP resolveu (<see cref="NivelResolucaoEndereco"/>).</summary>
    public string NivelResolucao { get; private set; } = string.Empty;

    /// <summary>Estratégia de resolução do CEP (ramo da cascata DNE).</summary>
    public string Origem { get; private set; } = string.Empty;

    /// <summary>Instante do carimbo server-side do display cache (frescura).</summary>
    public DateTimeOffset? DisplayAtualizadoEm { get; private set; }

    // Materialização do EF Core; os dados entram por Criar.
    private ReferenciaEnderecoGeo()
    {
    }

    /// <summary>
    /// Cria a referência de endereço validando formato. Soma as recusas independentes, cada uma no seu campo (relativo ao
    /// endereço, como <c>cep</c> e <c>cidade.nome</c>), com os códigos de <see cref="EnderecoReferenciaErrorCodes"/> e
    /// <see cref="CidadeReferenciaErrorCodes"/>; a primeira é a que <see cref="Result.Error"/> devolve. O
    /// <paramref name="displayAtualizadoEm"/> é carimbado server-side pelo handler.
    /// </summary>
    public static Result<ReferenciaEnderecoGeo> Criar(DadosDoEndereco dados, DateTimeOffset? displayAtualizadoEm)
    {
        ArgumentNullException.ThrowIfNull(dados);

        List<FieldError> erros = [];
        ConferirCep(dados.Cep, erros);
        erros.AddRange(CamposDaCidadeDoEndereco.Apontar(ReferenciaCidadeGeo.Validar(dados.CidadeCodigoIbge, dados.CidadeNome, dados.CidadeUf).Errors));
        ConferirTamanhos(dados, erros);
        ConferirCoordenadas(dados.Latitude, dados.Longitude, erros);
        ConferirNivel(dados.NivelResolucao, erros);
        ConferirOrigem(dados.Origem, erros);

        return erros.Count > 0
            ? Result<ReferenciaEnderecoGeo>.ValidationFailure(erros)
            : Result<ReferenciaEnderecoGeo>.Success(Normalizado(dados, displayAtualizadoEm));
    }

    private static ReferenciaEnderecoGeo Normalizado(DadosDoEndereco dados, DateTimeOffset? displayAtualizadoEm) =>
        new ReferenciaEnderecoGeo
        {
            Cep = Normalizar(dados.Cep),
            Logradouro = NormalizarOpcional(dados.Logradouro),
            Numero = NormalizarOpcional(dados.Numero),
            Complemento = NormalizarOpcional(dados.Complemento),
            Bairro = NormalizarOpcional(dados.Bairro),
            Distrito = NormalizarOpcional(dados.Distrito),
            DisplayAtualizadoEm = displayAtualizadoEm,
        }.ComACidadeEAResolucao(dados);

    private ReferenciaEnderecoGeo ComACidadeEAResolucao(DadosDoEndereco dados)
    {
        CidadeCodigoIbge = Normalizar(dados.CidadeCodigoIbge);
        CidadeNome = Normalizar(dados.CidadeNome);
        CidadeUf = Normalizar(dados.CidadeUf).ToUpperInvariant();
        Latitude = dados.Latitude;
        Longitude = dados.Longitude;
        NivelResolucao = Normalizar(dados.NivelResolucao);
        Origem = Normalizar(dados.Origem);
        return this;
    }

    /// <summary>
    /// Valida a coerência cidade↔CEP (CA-04): quando há snapshot de cidade no
    /// endereço e referência de cidade na entidade, ambos devem ter o mesmo
    /// código IBGE e a mesma UF. Sucesso quando qualquer lado está ausente
    /// (a obrigatoriedade da cidade quando há endereço é regra da entidade).
    /// </summary>
    public static Result ValidarCoerencia(
        string? enderecoCidadeCodigoIbge,
        string? enderecoCidadeUf,
        string? cidadeCodigoIbge,
        string? cidadeUf) =>
        string.IsNullOrWhiteSpace(enderecoCidadeCodigoIbge) || string.IsNullOrWhiteSpace(cidadeCodigoIbge) || CidadeCoerente(enderecoCidadeCodigoIbge, enderecoCidadeUf, cidadeCodigoIbge, cidadeUf)
            ? Result.Success()
            : Result.Failure(new DomainError(
                EnderecoReferenciaErrorCodes.CidadeIncoerente,
                "A cidade do endereço (resolvida pelo CEP) deve coincidir com a referência de cidade da entidade."));

    private static bool CidadeCoerente(string enderecoCodigo, string? enderecoUf, string codigo, string? uf) =>
        string.Equals(enderecoCodigo.Trim(), codigo.Trim(), StringComparison.Ordinal)
        && string.Equals(enderecoUf?.Trim(), uf?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Compara o conteúdo de dois endereços ignorando
    /// <see cref="DisplayAtualizadoEm"/> — usado para decidir o re-carimbo do
    /// display cache só quando o conteúdo muda (espelha a semântica da cidade).
    /// </summary>
    public bool ConteudoEquivale(ReferenciaEnderecoGeo? outro) =>
        outro is not null && MesmoEndereco(outro) && MesmaCidadeEResolucao(outro);

    private bool MesmoEndereco(ReferenciaEnderecoGeo outro) =>
        string.Equals(Cep, outro.Cep, StringComparison.Ordinal)
        && string.Equals(Logradouro, outro.Logradouro, StringComparison.Ordinal)
        && string.Equals(Numero, outro.Numero, StringComparison.Ordinal)
        && string.Equals(Complemento, outro.Complemento, StringComparison.Ordinal)
        && string.Equals(Bairro, outro.Bairro, StringComparison.Ordinal)
        && string.Equals(Distrito, outro.Distrito, StringComparison.Ordinal);

    private bool MesmaCidadeEResolucao(ReferenciaEnderecoGeo outro) =>
        string.Equals(CidadeCodigoIbge, outro.CidadeCodigoIbge, StringComparison.Ordinal)
        && string.Equals(CidadeNome, outro.CidadeNome, StringComparison.Ordinal)
        && string.Equals(CidadeUf, outro.CidadeUf, StringComparison.Ordinal)
        && Latitude == outro.Latitude
        && Longitude == outro.Longitude
        && string.Equals(NivelResolucao, outro.NivelResolucao, StringComparison.Ordinal)
        && string.Equals(Origem, outro.Origem, StringComparison.Ordinal);

    private static readonly CamposDaCidade CamposDaCidadeDoEndereco = new("cidade.codigoIbge", "cidade.nome", "cidade.uf");

    private static void ConferirCep(string? cep, List<FieldError> erros)
    {
        if (string.IsNullOrWhiteSpace(cep))
        {
            erros.Add(Recusa("cep", EnderecoReferenciaErrorCodes.CepObrigatorio, "CEP do endereço é obrigatório."));
        }
        else if (cep.Trim().Length != CepLength || !cep.Trim().All(char.IsAsciiDigit))
        {
            erros.Add(Recusa("cep", EnderecoReferenciaErrorCodes.CepFormatoInvalido, $"CEP do endereço deve ter exatamente {CepLength} dígitos numéricos."));
        }
    }

    private static void ConferirTamanhos(DadosDoEndereco dados, List<FieldError> erros) =>
        erros.AddRange(new (string? Valor, int Maximo, string Codigo, string Campo)[]
            {
                (dados.Logradouro, LogradouroMaxLength, EnderecoReferenciaErrorCodes.LogradouroTamanho, "logradouro"),
                (dados.Numero, NumeroMaxLength, EnderecoReferenciaErrorCodes.NumeroTamanho, "numero"),
                (dados.Complemento, ComplementoMaxLength, EnderecoReferenciaErrorCodes.ComplementoTamanho, "complemento"),
                (dados.Bairro, BairroMaxLength, EnderecoReferenciaErrorCodes.BairroTamanho, "bairro"),
                (dados.Distrito, DistritoMaxLength, EnderecoReferenciaErrorCodes.DistritoTamanho, "distrito"),
            }
            .Where(static campo => campo.Valor is not null && campo.Valor.Trim().Length > campo.Maximo)
            .Select(static campo => Recusa(campo.Campo, campo.Codigo, $"Campo de endereço excede o tamanho máximo de {campo.Maximo} caracteres.")));

    private static void ConferirCoordenadas(decimal? latitude, decimal? longitude, List<FieldError> erros)
    {
        if (latitude is < LatitudeMin or > LatitudeMax)
        {
            erros.Add(Recusa("latitude", EnderecoReferenciaErrorCodes.LatitudeForaDeFaixa, $"Latitude deve estar entre {LatitudeMin} e {LatitudeMax}."));
        }

        if (longitude is < LongitudeMin or > LongitudeMax)
        {
            erros.Add(Recusa("longitude", EnderecoReferenciaErrorCodes.LongitudeForaDeFaixa, $"Longitude deve estar entre {LongitudeMin} e {LongitudeMax}."));
        }
    }

    private static void ConferirNivel(string? nivelResolucao, List<FieldError> erros)
    {
        if (string.IsNullOrWhiteSpace(nivelResolucao))
        {
            erros.Add(Recusa("nivelResolucao", EnderecoReferenciaErrorCodes.NivelResolucaoObrigatorio, "Nível de resolução do endereço é obrigatório."));
        }
        else if (!NivelResolucaoEndereco.EhValido(nivelResolucao.Trim()))
        {
            erros.Add(Recusa("nivelResolucao", EnderecoReferenciaErrorCodes.NivelResolucaoInvalido, "Nível de resolução inválido — use logradouro, bairro, distrito ou cidade."));
        }
    }

    private static void ConferirOrigem(string? origem, List<FieldError> erros)
    {
        if (string.IsNullOrWhiteSpace(origem))
        {
            erros.Add(Recusa("origem", EnderecoReferenciaErrorCodes.OrigemObrigatoria, "Origem da resolução do endereço é obrigatória."));
        }
        else if (origem.Trim().Length > ReferenciaCidadeGeo.OrigemMaxLength)
        {
            erros.Add(Recusa("origem", EnderecoReferenciaErrorCodes.OrigemTamanho, $"Origem do endereço deve ter no máximo {ReferenciaCidadeGeo.OrigemMaxLength} caracteres."));
        }
    }

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));

    // Só chega aqui o texto já aceito, que não é vazio.
    private static string Normalizar(string? valor) => valor?.Trim() ?? string.Empty;

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
