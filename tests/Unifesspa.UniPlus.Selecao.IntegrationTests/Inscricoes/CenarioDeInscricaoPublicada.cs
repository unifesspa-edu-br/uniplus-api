namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A montagem que as classes de teste da inscrição sobre o processo publicado compartilham: um processo
/// publicado e divulgado, servido pelos handlers de inscrição e pelo <see cref="InscricaoRepository"/>
/// contra Postgres real, com os repositórios de produção (<see cref="ProcessoSeletivoRepository"/>,
/// <see cref="CertameDivulgadoRepository"/>) e o codec vivo de produção (<see cref="EnvelopeCodec"/>),
/// em vez de um grafo fabricado à parte com repositórios substitutos.
/// </summary>
internal sealed class CenarioDeInscricaoPublicada
{
    private readonly InscricaoDbFixture _fixture;
    private readonly TimeProvider _relogio;

    public CenarioDeInscricaoPublicada(InscricaoDbFixture fixture, TimeProvider? relogio = null)
    {
        _fixture = fixture;
        _relogio = relogio ?? DentroDoPeriodo;
    }

    internal static IRegistroCodecsEnvelope RegistroCodecs { get; } = new EnvelopeCodec();

    public string StringDeConexao => _fixture.ConnectionString;

    public string? NomeSocialDoLogin { get; set; }

    public string? NomeCivilDoLogin { get; set; }

    public UniPlusDbContext CriarDbContext() => _fixture.CreateDbContext();

    public InscricaoRepository NovoRepositorioDeInscricao(UniPlusDbContext db) =>
        RepositoriosDaInscricaoDeTeste.Inscricoes(db, _fixture);

    public ComprovanteDaInscricaoRepository NovoRepositorioDeComprovantes(UniPlusDbContext db) =>
        RepositoriosDaInscricaoDeTeste.Comprovantes(db, _fixture);

    public async Task<(Guid ProcessoId, InscricaoDto Inscricao)> PublicarEIniciarAsync(UniPlusDbContext db, ProcessoSeletivo processo, Cpf cpf)
    {
        (Guid processoId, _) = await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo);
        Result<InscricaoDto> iniciar = await IniciarRascunhoAsync(db, processoId, UsuarioComCpf(cpf));
        iniciar.IsSuccess.Should().BeTrue(iniciar.Error?.Message);
        return (processoId, iniciar.Value!);
    }

    public static async Task<ContextoDaVersaoFixada> ContextoAsync(UniPlusDbContext db, Guid versaoId, Guid processoId)
    {
        Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs)
            .ResolverAsync(versaoId, processoId, ofertaCursoId: null, null, CancellationToken.None);
        contexto.IsSuccess.Should().BeTrue(contexto.Error?.Message);
        return contexto.Value!;
    }

    /// <summary>Inicia a inscrição do usuário no processo publicado, sem conferência de endereço pelo geo.</summary>
    public async Task<Result<InscricaoDto>> IniciarRascunhoAsync(
        UniPlusDbContext db, Guid processoId, IUserContext usuario, IConferenciaEnderecoGeo? geo = null, IUniPlusEncryptionService? cifra = null) =>
        await IniciarInscricaoCommandHandler.Handle(new IniciarInscricaoCommand(processoId), new InscricaoDoDono(RepositoriosDaInscricaoDeTeste.Consultas(db, _fixture, cifra ?? _fixture.Encryption), usuario), usuario,
            new InicioDaInscricao(NovoRepositorioDeInscricao(db), ProcessoSeletivoRepositoryDeTeste.Criar(db),
                new PeriodoDaInscricaoResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs, Fuso()), usuario, DentroDoPeriodo, RegistroCodecs),
            Leitura(db, geo ?? Substitute.For<IConferenciaEnderecoGeo>()), db, CancellationToken.None);

    /// <summary>Inicia a inscrição da Fernanda no processo publicado e devolve o ETag com que ela é enviada.</summary>
    public async Task<string> IniciarComoFernandaAsync(UniPlusDbContext db, Guid processoId)
    {
        Result<InscricaoDto> iniciar = await IniciarRascunhoAsync(db, processoId, UsuarioComCpf(PersonasDeTeste.FernandaDrumond), GeoQueConfirma());
        iniciar.IsSuccess.Should().BeTrue(iniciar.Error?.Message);
        return iniciar.Value!.ETag;
    }

    public async Task<Result<InscricaoDto>> ObterAsync(UniPlusDbContext db, Guid processoId, IUserContext usuario) =>
        await ObterInscricaoQueryHandler.Handle(new ObterInscricaoQuery(processoId), new InscricaoDoDono(RepositoriosDaInscricaoDeTeste.Consultas(db, _fixture), usuario), Leitura(db), CancellationToken.None);

    private LeituraDaInscricao Leitura(UniPlusDbContext db, IConferenciaEnderecoGeo? geo = null) =>
        new(new VersaoDaInscricaoResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs),
            new ContextoDaVersaoFixadaResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs),
            new VisaoDaInscricaoDoCandidato(CenarioDeInscricaoPublicada.CorrecoesSemPendencia(),
                new DocumentosEnviadosDaInscricao(Substitute.For<IDocumentoDaInscricaoRepository>(), CenarioDeInscricaoPublicada.CorrecoesSemPendencia(), PermissaoParaAlterarArquivos(ProcessoSeletivoRepositoryDeTeste.Criar(db))), new EnviosDeFormulario(db)),
            new PreparacaoDaAvaliacaoDaInscricao(geo ?? Substitute.For<IConferenciaEnderecoGeo>()), EnderecosSemCopia(), new RelogioDoEnvio(_relogio, Fuso()), new PrazoDaCorrecaoDaInscricao(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs, Fuso(), _relogio));

    public async Task<Result<IReadOnlyList<FormularioApresentadoDoProcessoDto>>> ObterFormulariosAsync(UniPlusDbContext db, Guid processoId, IUserContext usuario) =>
        await ObterFormulariosDaInscricaoQueryHandler.Handle(
            new ObterFormulariosDaInscricaoQuery(processoId), new InscricaoDoDono(RepositoriosDaInscricaoDeTeste.Consultas(db, _fixture), usuario),
            new VersaoDaInscricaoResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs), RegistroCodecs,
            CancellationToken.None);

    public async Task<Result<AvaliacaoDaInscricaoDto>> AvaliarAsync(
        UniPlusDbContext db, Guid processoId, IUserContext usuario, Dictionary<string, JsonElement>? respostas,
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>? grupos = null, Guid? faseId = null) =>
        await AvaliarInscricaoQueryHandler.Handle(new AvaliarInscricaoQuery(processoId, new AvaliacaoDaInscricaoRequest(respostas, grupos), faseId), new InscricaoDoDono(RepositoriosDaInscricaoDeTeste.Consultas(db, _fixture), usuario),
            new ConsultaDaAvaliacaoDaInscricao(new PeriodoDaInscricaoResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs, Fuso()),
                new VersaoDaInscricaoResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs), new ContextoDaVersaoFixadaResolver(ProcessoSeletivoRepositoryDeTeste.Criar(db), RegistroCodecs),
                new DocumentosEnviadosDaInscricao(Substitute.For<IDocumentoDaInscricaoRepository>(), CenarioDeInscricaoPublicada.CorrecoesSemPendencia(), PermissaoParaAlterarArquivos(ProcessoSeletivoRepositoryDeTeste.Criar(db))), new PreparacaoDaAvaliacaoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>()), Fuso(), EnderecosSemCopia()), DentroDoPeriodo, CancellationToken.None);

    public async Task<Result<ReciboDaInscricaoDto>> EnviarAsync(UniPlusDbContext db, Guid processoId, InscricaoRequest pedido, string etag, string numero,
        IComprovanteDaInscricaoRepository? comprovantes = null, IDocumentoDaInscricaoRepository? documentos = null) =>
        await SubmeterInscricaoCommandHandler.Handle(
            new SubmeterInscricaoCommand(processoId, pedido, PrecondicaoIfMatch.DeTags([etag])),
            ProcessoSeletivoRepositoryDeTeste.Criar(db),
            new InscricaoDoDono(RepositoriosDaInscricaoDeTeste.Consultas(db, _fixture), UsuarioParaEnvio()),
            Submissao(db, numero, comprovantes, documentos), db, CancellationToken.None);

    private SubmissaoDaInscricao Submissao(UniPlusDbContext db, string numero,
        IComprovanteDaInscricaoRepository? comprovantes, IDocumentoDaInscricaoRepository? repositorioDeDocumentos)
    {
        IProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        DocumentosEnviadosDaInscricao documentos = new(repositorioDeDocumentos ?? Substitute.For<IDocumentoDaInscricaoRepository>(), CenarioDeInscricaoPublicada.CorrecoesSemPendencia(), PermissaoParaAlterarArquivos(processos));
        IConferenciaEnderecoGeo geo = GeoQueConfirma();
        return new SubmissaoDaInscricao(
            new PreparacaoDoEnvioDaInscricao(new PeriodoDaInscricaoResolver(processos, RegistroCodecs, Fuso()),
                new VersaoDaInscricaoResolver(processos, RegistroCodecs), new ContextoDaVersaoFixadaResolver(processos, RegistroCodecs), _relogio, CorrecoesSemPendencia()),
            new ConferenciaDoEnvioDaInscricao(new ConferenciaDasRespostasDoEnvio(new ConferenciaDoEnderecoDaInscricao(geo), new ConferenciaDosMunicipiosDaInscricao(geo)),
                documentos, Fuso(), UsuarioParaEnvio()),
            new RegistroDoEnvioDaInscricao(NovoRepositorioDeInscricao(db), comprovantes ?? NovoRepositorioDeComprovantes(db), GeradorQueDevolve(numero),
                new ApuracaoDaConclusaoNoEnvio(new EnviosDeFormulario(db), new ConclusoesDeFase(db)), Substitute.For<IAplicacaoDaCorrecaoNoEnvio>(),
                new HistoricoDosDocumentosNoEnvio(db, new HistoricoDaInscricaoRepository(db))));
    }

    private IUserContext UsuarioParaEnvio()
    {
        IUserContext usuario = UsuarioComCpf(PersonasDeTeste.FernandaDrumond);
        usuario.NomeSocial.Returns(NomeSocialDoLogin);
        usuario.NomeCompleto.Returns(NomeCivilDoLogin ?? PersonasDeTeste.NomeFernandaDrumond);
        return usuario;
    }

    private static RascunhoDoCandidato Rascunho(IConsultasDaInscricaoDoDono consultas, IProcessoSeletivoRepository processos,
        IResolvedorFusoInstitucional fuso, IUserContext usuario) => new(
            new InscricaoAtivaDoCandidato(new InscricaoDoDono(consultas, usuario)), new PeriodoDaInscricaoResolver(processos, RegistroCodecs, fuso),
            new VersaoDaInscricaoResolver(processos, RegistroCodecs), new ContextoDaVersaoFixadaResolver(processos, RegistroCodecs),
            fuso, DentroDoPeriodo);

    public async Task<Result<InscricaoDto>> SalvarAsync(
        UniPlusDbContext db, Guid processoId, InscricaoRequest pedido, string etag, IConferenciaEnderecoGeo? geo = null)
    {
        IInscricaoRepository inscricoes = NovoRepositorioDeInscricao(db);
        IProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        IResolvedorFusoInstitucional fuso = Fuso();
        IUserContext usuario = UsuarioComCpf(PersonasDeTeste.FernandaDrumond);
        return await SalvarInscricaoCommandHandler.Handle(
            new SalvarInscricaoCommand(processoId, pedido, PrecondicaoIfMatch.DeTags([etag])),
            Rascunho(RepositoriosDaInscricaoDeTeste.Consultas(db, _fixture), processos, fuso, usuario),
            new SalvamentoDoRascunho(new ConferenciaDoPedidoDoRascunho(new ConferenciaDoEnderecoDaInscricao(geo ?? GeoQueConfirma())), inscricoes, db),
            new RespostaDoRascunho(new VisaoDaInscricaoDoCandidato(CenarioDeInscricaoPublicada.CorrecoesSemPendencia(), new DocumentosEnviadosDaInscricao(Substitute.For<IDocumentoDaInscricaoRepository>(), CenarioDeInscricaoPublicada.CorrecoesSemPendencia(), PermissaoParaAlterarArquivos(ProcessoSeletivoRepositoryDeTeste.Criar(db))), new EnviosDeFormulario(db)), new PreparacaoDaAvaliacaoDaInscricao(geo ?? GeoQueConfirma()), EnderecosSemCopia()),
            usuario,
            CancellationToken.None);
    }

    public async Task<(Inscricao Inscricao, IReadOnlyList<ComprovanteInscricao> Comprovantes)> RelerAsync(Guid processoId)
    {
        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        ConsultasDaInscricaoDoDono consultas = RepositoriosDaInscricaoDeTeste.Consultas(leitura, _fixture);
        DonoDaInscricao dono = (await consultas.ObterDonoDaAtivaPorProcessoECpfAsync(processoId, PersonasDeTeste.FernandaDrumond))!;
        Inscricao inscricao = (await consultas.ObterPorIdECpfEContaAsync(dono.InscricaoId, PersonasDeTeste.FernandaDrumond, dono.ContaId))!;
        return (inscricao, await NovoRepositorioDeComprovantes(leitura).ObterComprovantesAsync([inscricao.Id], CancellationToken.None));
    }

    public async Task<List<(int Posicao, string Origem, string Codigo)>> LinhasDaModalidadeAsync(Guid inscricaoId)
    {
        await using NpgsqlConnection connection = new(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT posicao, origem, valor_codigo FROM selecao.respostas_da_inscricao
            WHERE inscricao_id = @id AND codigo_do_dado = 'MODALIDADE' ORDER BY posicao
            """;
        command.Parameters.AddWithValue("id", inscricaoId);
        return await LerLinhasDaModalidadeAsync(command);
    }

    private static async Task<List<(int, string, string)>> LerLinhasDaModalidadeAsync(NpgsqlCommand command)
    {
        List<(int, string, string)> linhas = [];
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            linhas.Add((reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        }

        return linhas;
    }

    /// <summary>Dentro do período da fase que coleta a inscrição no processo publicado por este teste.</summary>
    internal static readonly TimeProvider DentroDoPeriodo = new RelogioFixo(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));

    /// <summary>Os endereços do acervo usados nos testes.</summary>
    internal static ICorrecaoPendenteRepository CorrecoesSemPendencia()
    {
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        repositorio.ObterDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => new CorrecoesDaInscricao(chamada.ArgAt<Guid>(0), new Dictionary<string, Guid>(), []));
        return repositorio;
    }

    internal static IEnderecoNoAcervoPublico EnderecosSemCopia() => Substitute.For<IEnderecoNoAcervoPublico>();

    internal static PermissaoParaAlterarArquivosResolver PermissaoParaAlterarArquivos(IProcessoSeletivoRepository processos) =>
        new(processos, RegistroCodecs, new PeriodoDaInscricaoResolver(processos, RegistroCodecs, Fuso()), Fuso());

    internal static IResolvedorFusoInstitucional Fuso()
    {
        IResolvedorFusoInstitucional fuso = Substitute.For<IResolvedorFusoInstitucional>();
        fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId)));
        return fuso;
    }

    internal static IUserContext UsuarioComCpf(Cpf cpf)
    {
        IUserContext contexto = Substitute.For<IUserContext>();
        contexto.Cpf.Returns(cpf.Valor);
        contexto.NomeCompleto.Returns(PersonasDeTeste.NomeFernandaDrumond);
        contexto.UserId.Returns("conta-fernanda-drumond");
        contexto.Issuer.Returns("https://idp.unifesspa.edu.br/realms/unifesspa");
        return contexto;
    }

    internal static InscricaoRequest PedidoDeEnvio(ProcessoSeletivo processo, IReadOnlyDictionary<string, JsonElement> doProcesso)
    {
        Dictionary<string, JsonElement> respostas = RespostasDeIdentificacao();
        AcrescentarDeclaracoesPessoais(respostas);
        AcrescentarContatos(respostas);
        foreach ((string dado, JsonElement valor) in doProcesso)
        {
            respostas[dado] = valor;
        }

        TermoExigidoFormulario termo = processo.TermosExigidos.Single();
        return new InscricaoRequest(
            processo.DistribuicaoVagas.Single().OfertaCursoOrigemId,
            respostas,
            GruposDoPedido(),
            [new AceiteDeTermoInput(FormularioDeTeste.CodigoDaInscricao, termo.Codigo, termo.VersaoId, termo.HashVersao)]);
    }

    private static Dictionary<string, JsonElement> RespostasDeIdentificacao() => new(StringComparer.Ordinal)
    {
        ["NOME"] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeFernandaDrumond),
        ["DESEJA_NOME_SOCIAL"] = JsonSerializer.SerializeToElement(false),
        ["NACIONALIDADE"] = JsonSerializer.SerializeToElement("BRASILEIRA"),
        ["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.FernandaDrumond.Valor),
        ["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement("RG"),
        ["RG_NUMERO"] = JsonSerializer.SerializeToElement("1234567"),
        ["RG_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("SSP"),
        ["RG_UF"] = JsonSerializer.SerializeToElement("PA"),
        ["RG_DATA_EMISSAO"] = JsonSerializer.SerializeToElement("2010-01-01"),
        ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement("2000-01-01"),
        ["NATURALIDADE_UF"] = JsonSerializer.SerializeToElement("PA"),
        ["NATURALIDADE_MUNICIPIO"] = JsonSerializer.SerializeToElement("1504208"),
    };

    private static void AcrescentarDeclaracoesPessoais(Dictionary<string, JsonElement> respostas)
    {
        respostas["NOME_MAE"] = JsonSerializer.SerializeToElement("Maria Drumond");
        respostas["ESTADO_CIVIL"] = JsonSerializer.SerializeToElement("SOLTEIRO");
        respostas["SEXO"] = JsonSerializer.SerializeToElement("FEMININO");
        respostas["SEXO_CIVIL"] = JsonSerializer.SerializeToElement("FEMININO");
        respostas["IDENTIDADE_GENERO"] = JsonSerializer.SerializeToElement("PREFIRO_NAO_INFORMAR");
        respostas["ORIENTACAO_SEXUAL"] = JsonSerializer.SerializeToElement("PREFIRO_NAO_INFORMAR");
        respostas["COR_RACA"] = JsonSerializer.SerializeToElement("NAO_DECLARADO");
    }

    private static void AcrescentarContatos(Dictionary<string, JsonElement> respostas)
    {
        respostas["EMAIL"] = JsonSerializer.SerializeToElement("fernanda.drumond@example.com");
        respostas["TELEFONE"] = JsonSerializer.SerializeToElement("94999999999");
        respostas["TIPO_ENDERECO"] = JsonSerializer.SerializeToElement("URBANO");
        respostas["ENDERECO_RESIDENCIAL"] = JsonSerializer.SerializeToElement(new { cep = "68500000", logradouro = "Rua Exemplo", bairro = "Bairro Modelo", cidade = new { codigoIbge = "1504208", uf = "PA" } });
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> GruposDoPedido() =>
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal)
            {
                ["COMPOSICAO_FAMILIAR"] =
                [
                    new OcorrenciaDeGrupoInscricaoInput("membro-1", new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                    {
                        ["RG_NUMERO_MEMBRO"] = JsonSerializer.SerializeToElement("7654321"),
                        ["PARENTESCO_MEMBRO_FAMILIA"] = JsonSerializer.SerializeToElement("Mãe"),
                    }),
                ],
            };

    internal static IConferenciaEnderecoGeo GeoQueConfirma()
    {
        IConferenciaEnderecoGeo geo = Substitute.For<IConferenciaEnderecoGeo>();
        geo.ConferirMunicipioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Success("Marabá"));
        geo.ConferirCepAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Success("Marabá"));
        geo.ResolverCepAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result<CepResolvido>.Success(new CepResolvido("1504208", "Marabá", "PA", "logradouro")));
        return geo;
    }

    internal static IGeradorDeNumeroInscricao GeradorQueDevolve(string numero)
    {
        IGeradorDeNumeroInscricao gerador = Substitute.For<IGeradorDeNumeroInscricao>();
        gerador.ProximoAsync(Arg.Any<CancellationToken>()).Returns(numero);
        return gerador;
    }
}
