namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class OrgaosEmissoresNaInscricaoTests
{
    private static readonly ValorDominioDeclaradoCongelado[] OrgaosRg =
    [
        new("SSP", "Secretaria de Segurança Pública (SSP)", 0),
        new("PC", "Polícia Civil (PC)", 1),
        new("DETRAN", "Departamento Estadual de Trânsito (DETRAN)", 2),
        new("IFP", "Instituto Félix Pacheco (IFP)", 3),
        new("PM", "Polícia Militar (PM)", 4),
        new("CBM", "Corpo de Bombeiros Militar (CBM)", 5),
        new("EB", "Exército Brasileiro (EB)", 6),
        new("MB", "Marinha do Brasil (MB)", 7),
        new("FAB", "Força Aérea Brasileira (FAB)", 8),
        new("DPF", "Departamento de Polícia Federal (DPF)", 9),
        new("MRE", "Ministério das Relações Exteriores (MRE)", 10),
        new("OUTRO", "Outro", 11),
    ];

    private static readonly ValorDominioDeclaradoCongelado[] OrgaosCin =
    [
        new("SSP", "Secretaria de Segurança Pública (SSP)", 0),
        new("PC", "Polícia Civil (PC)", 1),
        new("DETRAN", "Departamento Estadual de Trânsito (DETRAN)", 2),
        new("IFP", "Instituto Félix Pacheco (IFP)", 3),
        new("PM", "Polícia Militar (PM)", 4),
        new("CBM", "Corpo de Bombeiros Militar (CBM)", 5),
        new("EB", "Exército Brasileiro (EB)", 6),
        new("MB", "Marinha do Brasil (MB)", 7),
        new("FAB", "Força Aérea Brasileira (FAB)", 8),
        new("DPF", "Departamento de Polícia Federal (DPF)", 9),
        new("MRE", "Ministério das Relações Exteriores (MRE)", 10),
        new("OUTRO", "Outro", 11),
    ];

    private static readonly ValorDominioDeclaradoCongelado[] OrgaosConselho =
    [
        new("OAB", "Ordem dos Advogados do Brasil (OAB)", 0), new("CRM", "Conselho Regional de Medicina (CRM)", 1),
        new("CREA", "Conselho Regional de Engenharia e Agronomia (CREA)", 2), new("CRC", "Conselho Regional de Contabilidade (CRC)", 3),
        new("COREN", "Conselho Regional de Enfermagem (COREN)", 4), new("CRO", "Conselho Regional de Odontologia (CRO)", 5),
        new("CRF", "Conselho Regional de Farmácia (CRF)", 6), new("CRP", "Conselho Regional de Psicologia (CRP)", 7),
        new("CRN", "Conselho Regional de Nutricionistas (CRN)", 8), new("CREFITO", "Conselho Regional de Fisioterapia e Terapia Ocupacional (CREFITO)", 9),
        new("CRMV", "Conselho Regional de Medicina Veterinária (CRMV)", 10), new("CRBIO", "Conselho Regional de Biologia (CRBio)", 11),
        new("CRQ", "Conselho Regional de Química (CRQ)", 12), new("CRA", "Conselho Regional de Administração (CRA)", 13),
        new("CREF", "Conselho Regional de Educação Física (CREF)", 14),
        new("CRESS", "Conselho Regional de Serviço Social (CRESS)", 15),
        new("CAU", "Conselho de Arquitetura e Urbanismo (CAU)", 16),
        new("CRECI", "Conselho Regional de Corretores de Imóveis (CRECI)", 17),
        new("OUTRO", "Outro", 18),
    ];

    private readonly CenarioDeInscricaoPublicada _cenario;

    public OrgaosEmissoresNaInscricaoTests(InscricaoDbFixture fixture) => _cenario = new(fixture);

    [Fact]
    public async Task Publicacao_OrgaosDoRg_CongelaListaNaOrdem() =>
        await ConferirListaAsync("RG_ORGAO_EMISSOR", nameof(Publicacao_OrgaosDoRg_CongelaListaNaOrdem),
        OrgaosRg);

    [Fact]
    public async Task Publicacao_OrgaosDoCin_CongelaListaNaOrdem() =>
        await ConferirListaAsync("CIN_ORGAO_EMISSOR", nameof(Publicacao_OrgaosDoCin_CongelaListaNaOrdem),
        OrgaosCin);

    [Fact]
    public async Task Publicacao_OrgaosDoCnh_CongelaListaNaOrdem() =>
        await ConferirListaAsync("CNH_ORGAO_EMISSOR", nameof(Publicacao_OrgaosDoCnh_CongelaListaNaOrdem),
        [
            new("DETRAN", "Departamento Estadual de Trânsito (DETRAN)", 0),
            new("OUTRO", "Outro", 1),
        ]);

    [Fact]
    public async Task Publicacao_OrgaosDoPassaporte_CongelaListaNaOrdem() =>
        await ConferirListaAsync("PASSAPORTE_ORGAO_EMISSOR", nameof(Publicacao_OrgaosDoPassaporte_CongelaListaNaOrdem),
        [
            new("DPF", "Polícia Federal", 0),
            new("REPARTICAO_CONSULAR", "Repartição consular (consulado ou embaixada)", 1),
            new("MRE", "Ministério das Relações Exteriores (passaporte diplomático e oficial)", 2),
            new("OUTRO", "Outro", 3),
        ]);

    [Fact]
    public async Task Publicacao_OrgaosDaCarteiraDeTrabalho_CongelaListaNaOrdem() =>
        await ConferirListaAsync("CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR", nameof(Publicacao_OrgaosDaCarteiraDeTrabalho_CongelaListaNaOrdem),
        [
            new("MTE", "Ministério do Trabalho e Emprego", 0),
            new("OUTRO", "Outro", 1),
        ]);

    [Fact]
    public async Task Publicacao_OrgaosDaCarteiraConselhoProfissional_CongelaListaNaOrdem() =>
        await ConferirListaAsync("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR", nameof(Publicacao_OrgaosDaCarteiraConselhoProfissional_CongelaListaNaOrdem),
        OrgaosConselho);

    [Fact]
    public async Task Publicacao_OrgaosDaIdentidadeMilitar_CongelaListaNaOrdem() =>
        await ConferirListaAsync("IDENTIDADE_MILITAR_ORGAO_EMISSOR", nameof(Publicacao_OrgaosDaIdentidadeMilitar_CongelaListaNaOrdem),
        [
            new("EB", "Exército", 0),
            new("MB", "Marinha", 1),
            new("FAB", "Aeronáutica", 2),
            new("PM", "Polícia Militar", 3),
            new("CBM", "Corpo de Bombeiros Militar", 4),
            new("OUTRO", "Outro", 5),
        ]);

    [Fact]
    public async Task Envio_OutroSemNome_RecusaSomenteONome()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Envio_OutroSemNome_RecusaSomenteONome));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, await OpcoesDaPublicacaoAsync(db, processo), relogio: DentroDoPeriodo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        InscricaoRequest pedido = PedidoDeEnvio(processo, RespostasDoDocumento("CNH", "CNH_ORGAO_EMISSOR", "OUTRO"));

        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId, pedido, etag, "00000871");

        envio.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", InscricaoErrorCodes.ItemObrigatorioAusente));
    }

    [Fact]
    public async Task Envio_OutroComNome_Aceita()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Envio_OutroComNome_Aceita));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, await OpcoesDaPublicacaoAsync(db, processo), relogio: DentroDoPeriodo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        Dictionary<string, JsonElement> respostas = RespostasDoDocumento("CNH", "CNH_ORGAO_EMISSOR", "OUTRO");
        respostas["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"] = JsonSerializer.SerializeToElement("Órgão fictício");
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId, PedidoDeEnvio(processo, respostas), etag, "00000874");
        envio.IsSuccess.Should().BeTrue(string.Join("; ", envio.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
    }

    [Fact]
    public async Task Envio_IdentidadeFuncionalComNome_Aceita()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Envio_IdentidadeFuncionalComNome_Aceita));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, await OpcoesDaPublicacaoAsync(db, processo), relogio: DentroDoPeriodo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        InscricaoRequest pedido = PedidoDeEnvio(processo, RespostasDoDocumento("IDENTIDADE_FUNCIONAL", "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "Órgão fictício"));

        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId, pedido, etag, "00000872");

        envio.IsSuccess.Should().BeTrue(string.Join("; ", envio.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
    }

    [Fact]
    public async Task Envio_TrocaDeIdentidadeMilitarParaCnh_DesconsideraOrgaoAnterior()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Envio_TrocaDeIdentidadeMilitarParaCnh_DesconsideraOrgaoAnterior));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, await OpcoesDaPublicacaoAsync(db, processo), relogio: DentroDoPeriodo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        Result<InscricaoDto> salvo = await SalvarIdentidadeMilitarAsync(db, processo, processoId, etag);
        InscricaoRequest cnh = PedidoDeEnvio(processo, RespostasDoDocumento("CNH", "CNH_ORGAO_EMISSOR", "DETRAN"));

        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId, cnh, salvo.Value!.ETag, "00000873");

        envio.IsSuccess.Should().BeTrue(string.Join("; ", envio.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        await ConferirComprovanteAsync(processoId);
    }

    private async Task<Result<InscricaoDto>> SalvarIdentidadeMilitarAsync(UniPlusDbContext db, ProcessoSeletivo processo, Guid processoId, string etag)
    {
        InscricaoRequest militar = PedidoDeEnvio(processo, RespostasDoDocumento("IDENTIDADE_MILITAR", "IDENTIDADE_MILITAR_ORGAO_EMISSOR", "EB"));
        Result<InscricaoDto> salvo = await _cenario.SalvarAsync(db, processoId, militar, etag);
        salvo.IsSuccess.Should().BeTrue(string.Join("; ", salvo.Errors.Select(static e => $"{e.Field}: {e.Error.Code} - {e.Error.Message}")));
        return salvo;
    }

    private async Task ConferirComprovanteAsync(Guid processoId)
    {
        (_, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(processoId);
        ComprovanteInscricao comprovante = comprovantes.Should().ContainSingle().Subject;
        comprovante.Respostas.Should().NotContainKey("IDENTIDADE_MILITAR_ORGAO_EMISSOR");
        comprovante.Respostas["CNH_ORGAO_EMISSOR"].GetString().Should().Be("DETRAN");
    }

    private async Task ConferirListaAsync(string campo, string nome, IReadOnlyList<ValorDominioDeclaradoCongelado> esperado)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nome);
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo, await OpcoesDaPublicacaoAsync(db, processo), relogio: DentroDoPeriodo);
        VersaoConfiguracao versao = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterVersoesAsync(processoId, CancellationToken.None)).Single();
        EnvelopeReidratado envelope = RegistroCodecs.Reidratar(versao).Value!;
        envelope.DadosDeCatalogo.ValoresSelecionaveisCongelados![campo].Should().Equal(esperado);
    }

    private static async Task<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> OpcoesDaPublicacaoAsync(
        UniPlusDbContext db, ProcessoSeletivo processo)
    {
        ServiceCollection services = new();
        services.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(db));
        services.AddConfiguracaoInfrastructure();
        await using ServiceProvider provider = services.BuildServiceProvider();
        IReadOnlyList<DadoCandidatoView> catalogo = await provider.GetRequiredService<IDadoCandidatoReader>().ListarAsync();
        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado = ResolvedorValoresSelecionaveisCongelados.Resolver(processo, catalogo.ToDictionary(static d => d.Codigo, StringComparer.Ordinal));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        return resultado.Value!;
    }

    private static Dictionary<string, JsonElement> RespostasDoDocumento(string documento, string campo, string orgao) => new(StringComparer.Ordinal)
    {
        ["NACIONALIDADE"] = JsonSerializer.SerializeToElement("NATO"),
        ["COR_RACA"] = JsonSerializer.SerializeToElement("NAO_INFORMADO"),
        ["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement(documento),
        ["DOCUMENTO_IDENTIFICACAO_NUMERO"] = JsonSerializer.SerializeToElement("DOC-EXEMPLO"),
        ["DOCUMENTO_IDENTIFICACAO_UF"] = JsonSerializer.SerializeToElement("PA"),
        ["DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO"] = JsonSerializer.SerializeToElement("2010-01-01"),
        [campo] = JsonSerializer.SerializeToElement(orgao),
    };
}
