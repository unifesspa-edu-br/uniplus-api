namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A montagem que as classes de teste da inscrição gravada compartilham: o Postgres real da fixture, os dados comuns
/// (definições das respostas, o que o processo admite, a inscrição nova) e as operações de gravar, reler e consultar a
/// linha crua pelo repositório da inscrição.
/// </summary>
internal sealed class CenarioDaInscricaoGravada
{
    /// <summary>A linha crua do comprovante da inscrição: o jsonb em claro e a área cifrada.</summary>
    public const string ComprovanteCru =
        "SELECT respostas::text, sensiveis_cifrados FROM selecao.comprovantes_inscricao WHERE inscricao_id = @id";

    internal static readonly Guid OfertaDoProcesso = Guid.CreateVersion7();
    internal static readonly Guid VersaoDoTermoVeracidade = Guid.CreateVersion7();

    internal static readonly Dictionary<string, DefinicaoDaResposta> DefinicoesDasRespostas = new(StringComparer.Ordinal)
    {
        ["CPF"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        ["NOME_SOCIAL"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false),
        ["DESEJA_NOME_SOCIAL"] = new(TipoDoValorDeResposta.SimOuNao, Multivalorado: false, Identificador: false),
        ["DATA_NASCIMENTO"] = new(TipoDoValorDeResposta.Data, Multivalorado: false, Identificador: false),
        ["MODALIDADES"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: true, Identificador: false),
        ["ENDERECO_RESIDENCIAL"] = new(TipoDoValorDeResposta.Endereco, Multivalorado: false, Identificador: false),
        ["RG_NUMERO"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        ["PARENTESCO_MEMBRO_FAMILIA"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false),
        ["DOCUMENTO_IDENTIFICACAO"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false),
        ["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: false),
        ["DOCUMENTO_IDENTIFICACAO_UF"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false),
        ["DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO"] = new(TipoDoValorDeResposta.Data, Multivalorado: false, Identificador: false),
        ["DOCUMENTO_IDENTIFICACAO_NUMERO"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        ["SEXO_CIVIL"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false),
        ["IDENTIDADE_GENERO"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false, CifraIndividual: true),
        ["ORIENTACAO_SEXUAL"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false, CifraIndividual: true),
    };

    // O número genérico é um campo adicional do cenário, usado nas provas de cifra; não integra o conjunto básico.
    private static readonly string[] DadosAdicionais = ["DOCUMENTO_IDENTIFICACAO_NUMERO"];

    internal static readonly RespostasAdmitidas Admitidas = new(
        DefinicoesDasRespostas,
        new HashSet<string>(["CPF", "NOME_SOCIAL", "DESEJA_NOME_SOCIAL", "DATA_NASCIMENTO", "MODALIDADES", "ENDERECO_RESIDENCIAL", "RG_NUMERO", "DOCUMENTO_IDENTIFICACAO", "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "DOCUMENTO_IDENTIFICACAO_UF", "DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO", "SEXO_CIVIL", "IDENTIDADE_GENERO", "ORIENTACAO_SEXUAL", .. DadosAdicionais], StringComparer.Ordinal),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["COMPOSICAO_FAMILIAR"] = new HashSet<string>(StringComparer.Ordinal) { "RG_NUMERO", "PARENTESCO_MEMBRO_FAMILIA" },
        },
        new HashSet<Guid> { OfertaDoProcesso },
        new Dictionary<TermoNoFormulario, TermoAdmitido>() { [FormularioDeTeste.TermoDaInscricao("TERMO_VERACIDADE")] = new(VersaoDoTermoVeracidade, "sha256-abc", "Termo de teste") }, FormulariosDoProcessoDeTeste.Produtores(DefinicoesDasRespostas.Keys.Concat(["FAIXA_ETARIA", "UF_RESIDENCIA", "MODALIDADE", "MODALIDADE_SEGUNDA_OPCAO"]), ["COMPOSICAO_FAMILIAR"]));

    internal static readonly Dictionary<string, DefinicaoDaResposta> DefinicoesDosDerivados = new(StringComparer.Ordinal)
    {
        ["FAIXA_ETARIA"] = new(TipoDoValorDeResposta.Numero, Multivalorado: false, Identificador: false),
        ["UF_RESIDENCIA"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false),
    };

    private static readonly Guid VersaoFormulario = Guid.CreateVersion7();

    private readonly InscricaoDbFixture _fixture;

    public CenarioDaInscricaoGravada(InscricaoDbFixture fixture) => _fixture = fixture;

    public IUniPlusEncryptionService Encryption => _fixture.Encryption;

    internal static Inscricao NovaInscricao(
        Cpf cpf, Guid processo, string conta = "conta-1", string emissor = "https://issuer", Guid? versaoFormulario = null)
    {
        Result<Inscricao> inicio = Inscricao.Iniciar(processo, cpf, conta, emissor, versaoFormulario ?? VersaoFormulario, RespostasAdmitidasDeTeste.ComFormularioDoCpf());
        inicio.IsSuccess.Should().BeTrue();
        Inscricao inicial = inicio.Value!;
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(
            inicial.Formulario.VersaoFormularioId, inicial.Formulario.Preenchimento, inicial.Formulario.Derivados,
            inicial.Formulario.DefinicoesDasRespostas, Admitidas.Formularios);
        return Inscricao.Reidratar(inicial.Id, processo, inicial.Titular, inicial.Estado, formulario, inicial.Revisao,
            new DatasDeGravacaoDaInscricao(inicial.CreatedAt, inicial.UpdatedAt));
    }

    internal static PrecondicaoIfMatch PrecondicaoDe(Inscricao inscricao) => PrecondicaoIfMatch.DeTags([inscricao.ETag]);

    internal static AceiteDeTermo AceiteDoTermoDeVeracidade() => new(FormularioDeTeste.CodigoDaInscricao, "TERMO_VERACIDADE", VersaoDoTermoVeracidade, "sha256-abc");

    internal static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> SemGrupos() => new(StringComparer.Ordinal);

    internal static Dictionary<string, JsonElement> Respostas(params (string Codigo, object Valor)[] respostas) =>
        respostas.ToDictionary(static r => r.Codigo, static r => JsonSerializer.SerializeToElement(r.Valor), StringComparer.Ordinal);

    internal static PreenchimentoDoCandidato PreenchimentoComNomeSocial(string nomeSocial) => PreenchimentoDoCandidato.ParaValidacao(
        OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(("NOME_SOCIAL", nomeSocial)), SemGrupos(), []);

    internal static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> Familia(params string[] membros) =>
        new(StringComparer.Ordinal)
        {
            ["COMPOSICAO_FAMILIAR"] =
            [
                .. membros.Select(m => new OcorrenciaDeGrupoInscricao(m, Respostas(("RG_NUMERO", $"rg-{m}"), ("PARENTESCO_MEMBRO_FAMILIA", "FILHO")))),
            ],
        };

    /// <summary>Envia a inscrição com o conteúdo dado, ou com o envio mais simples quando não se dá nenhum.</summary>
    internal static Result<ComprovanteInscricao> Enviar(Inscricao inscricao, string numero, ConteudoDoEnvio? conteudo = null)
    {
        ConteudoDoEnvio envio = conteudo ?? new ConteudoDoEnvio();

        return inscricao.Submeter(numero,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, envio.SegundaOfertaDeCurso), envio.Respostas, SemGrupos(), []), envio.Admitidas,
            new ApuracaoDoEnvio(envio.Avaliacao, envio.Derivados, envio.DefinicoesDosDerivados, envio.Arquivos, null), PrecondicaoDe(inscricao), envio.Instante);
    }

    internal static ModalidadesDeConcorrencia Concorrendo(params ModalidadeDeConcorrencia[] modalidades) =>
        new(SituacaoDasModalidades.Concorre, modalidades, [], new DependenciasDaAvaliacao([], []));

    /// <summary>O envio com a oferta do processo na 1ª opção de curso e outra na 2ª, com as modalidades de cada uma.</summary>
    internal static ConteudoDoEnvio EnvioComDuasOpcoes(
        Guid segundaOferta, ModalidadeDeConcorrencia[] daPrimeira, ModalidadeDeConcorrencia[] daSegunda) => new()
        {
            Admitidas = Admitidas with { OfertasDeCurso = new HashSet<Guid> { OfertaDoProcesso, segundaOferta }, OpcoesDeCurso = new(2, false) },
            SegundaOfertaDeCurso = segundaOferta,
            Avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with
            {
                Modalidades = Concorrendo(daPrimeira),
                ModalidadesSegundaOpcao = Concorrendo(daSegunda),
            },
        };

    public UniPlusDbContext CriarDbContext() => _fixture.CreateDbContext();

    public MonolitoDbContext CriarDbContext(DbCommandInterceptor interceptor)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>(
            UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(_fixture.ConnectionString).AddInterceptors(interceptor).Options;
        return new MonolitoDbContext(opcoes);
    }

    public async Task<Inscricao> GravarCanceladaAsync(Inscricao inscricao, string numero, DateTimeOffset instante, ConteudoDoEnvio? conteudo = null)
    {
        Enviar(inscricao, numero, conteudo).IsSuccess.Should().BeTrue();
        await GravarAsync(inscricao);
        await CancelarAsync(inscricao.Id, null, instante);
        return inscricao;
    }

    public ConsultasDaInscricaoDoDono Consultas(UniPlusDbContext contexto) =>
        RepositoriosDaInscricaoDeTeste.Consultas(contexto, _fixture);

    public InscricaoRepository Repositorio(UniPlusDbContext contexto) =>
        RepositoriosDaInscricaoDeTeste.Inscricoes(contexto, _fixture);

    public ComprovanteDaInscricaoRepository Comprovantes(UniPlusDbContext contexto) =>
        RepositoriosDaInscricaoDeTeste.Comprovantes(contexto, _fixture);

    /// <summary>Grava a inscrição e os comprovantes dela, na ordem dada, numa só transação.</summary>
    public async Task GravarAsync(Inscricao inscricao, params ComprovanteInscricao[] comprovantes)
    {
        await using UniPlusDbContext contexto = CriarDbContext();
        InscricaoRepository repositorio = Repositorio(contexto);
        await repositorio.AdicionarAsync(inscricao);
        foreach (ComprovanteInscricao comprovante in comprovantes)
        {
            await RepositoriosDaInscricaoDeTeste.Comprovantes(contexto, _fixture).AdicionarComprovanteAsync(comprovante);
        }

        await contexto.SaveChangesAsync();
    }

    /// <summary>Publica um processo só de quem chama, para o que o banco só grava em processo publicado, como o prazo de recurso.</summary>
    public async Task<Guid> PublicarProcessoAsync()
    {
        await using UniPlusDbContext contexto = CriarDbContext();
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao($"Processo com prazo de recurso {Guid.CreateVersion7()}");
        return (await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(contexto, processo)).ProcessoId;
    }

    public async Task<Guid> AcrescentarPrazoDeRecursoAsync(Guid processoId)
    {
        await using UniPlusDbContext contexto = CriarDbContext();
        return await PrazoDeRecursoNoBanco.AcrescentarAsync(contexto, processoId);
    }

    /// <summary>Grava uma inscrição, num processo só dela, com um comprovante por envio.</summary>
    public async Task<Inscricao> GravarEnviadaAsync(string numero, params ConteudoDoEnvio[] envios)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        ComprovanteInscricao[] comprovantes = [.. envios.Select(envio => Enviar(inscricao, numero, envio).Value!)];
        await GravarAsync(inscricao, comprovantes);
        return inscricao;
    }

    public async Task<Inscricao> LerAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext contexto = CriarDbContext();
        return (await Repositorio(contexto).ObterPorIdAsync(inscricaoId))!;
    }

    public async Task<Inscricao> LerAtivaAsync(Inscricao inscricao, Cpf cpf)
    {
        await using UniPlusDbContext contexto = CriarDbContext();
        ConsultasDaInscricaoDoDono consultas = Consultas(contexto);
        DonoDaInscricao dono = (await consultas.ObterDonoDaAtivaPorProcessoECpfAsync(inscricao.ProcessoSeletivoId, cpf))!;
        return (await consultas.ObterPorIdECpfEContaAsync(dono.InscricaoId, cpf, dono.ContaId))!;
    }

    public async Task<IReadOnlyList<ComprovanteInscricao>> ComprovantesGravadosAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext contexto = CriarDbContext();
        return await RepositoriosDaInscricaoDeTeste.Comprovantes(contexto, _fixture).ObterComprovantesAsync([inscricaoId], CancellationToken.None);
    }

    public async Task CancelarAsync(Guid inscricaoId, string? motivo, DateTimeOffset instante)
    {
        await using UniPlusDbContext contexto = CriarDbContext();
        InscricaoRepository repositorio = Repositorio(contexto);
        Inscricao lida = (await repositorio.ObterPorIdAsync(inscricaoId))!;
        lida.Cancelar(motivo, "conta-1", instante, PrecondicaoDe(lida)).IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(lida);
        await contexto.SaveChangesAsync();
    }

    public async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(_fixture.ConnectionString);
        await conexao.OpenAsync();

        return conexao;
    }

    /// <summary>Lê a linha crua do banco, sem passar pelo repositório: a consulta recebe o identificador da inscrição em <c>@id</c>.</summary>
    public async Task<List<T>> ConsultarAsync<T>(string consulta, Guid inscricaoId, Func<NpgsqlDataReader, T> ler)
    {
        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await using NpgsqlCommand comando = new(consulta, conexao);
        comando.Parameters.AddWithValue("id", inscricaoId);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<T> linhas = [];
        while (await leitor.ReadAsync())
        {
            linhas.Add(ler(leitor));
        }

        return linhas;
    }

    /// <summary>Altera a linha crua do banco, sem passar pelo repositório: o comando recebe o identificador da inscrição em <c>@id</c>.</summary>
    public async Task<int> ExecutarAsync(string comandoSql, Guid inscricaoId)
    {
        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await using NpgsqlCommand comando = new(comandoSql, conexao);
        comando.Parameters.AddWithValue("id", inscricaoId);

        return await comando.ExecuteNonQueryAsync();
    }
}
