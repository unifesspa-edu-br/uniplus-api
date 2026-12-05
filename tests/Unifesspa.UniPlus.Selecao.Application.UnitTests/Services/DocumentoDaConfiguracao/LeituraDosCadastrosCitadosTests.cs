namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os cadastros citados são lidos num instante único, de uma só leitura do relógio, e cada código vai uma vez ao cadastro. A
/// localidade que o Geo não confirma fica fora do dicionário, e a leitura não falha por isso: o rascunho é salvo mesmo sem o Geo.
/// Só a resposta de município inexistente e o código sem forma de município ficam sem causa; o Geo fora do ar ou com resposta
/// inconsistente (outra UF, nome recusado, erro desconhecido) deixa a causa da falta de conferência.
/// </summary>
public sealed class LeituraDosCadastrosCitadosTests
{
    // 23h30 de 16/11 em Belém: o dia civil do fuso institucional é 16, o dia UTC é 17.
    private static readonly DateTimeOffset Agora = new(2026, 11, 17, 2, 30, 0, TimeSpan.Zero);
    private static readonly Guid TermoDaConsulta = new("0a1b2c3d-0000-4000-8000-000000000001");
    private static readonly Guid VersaoDaConsulta = new("0a1b2c3d-0000-4000-8000-000000000002");
    private static readonly DateOnly DiaCivil = new(2026, 11, 16);
    private static readonly CodigosCitadosPorCadastro SemCodigos = new([], null, [], [], [], null, [], []);

    private readonly IUnidadeReader _unidades = Substitute.For<IUnidadeReader>();
    private readonly ITipoAtoPublicadoReader _tiposDeAto = Substitute.For<ITipoAtoPublicadoReader>();
    private readonly IRegraCatalogoReader _regras = Substitute.For<IRegraCatalogoReader>();
    private readonly IConferenciaEnderecoGeo _geo = Substitute.For<IConferenciaEnderecoGeo>();
    private readonly IDadoCandidatoReader _dadosDoCandidato = Substitute.For<IDadoCandidatoReader>();
    private readonly ITermoConsentimentoReader _termos = Substitute.For<ITermoConsentimentoReader>();
    private readonly IMotivoDeDecisaoRepository _motivos = Substitute.For<IMotivoDeDecisaoRepository>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly LeituraDosCadastrosCitados _leitura;

    public LeituraDosCadastrosCitadosTests()
    {
        _relogio.GetUtcNow().Returns(Agora);
        _tiposDeAto.ListarVigentesAsync(default!, default, default).ReturnsForAnyArgs([]);
        _leitura = new(
            _unidades,
            _geo,
            CadastrosDoCatalogo(),
            CadastrosDaConfiguracaoSemRegistro(),
            CadastrosDasVagasSemRegistro(),
            CadastrosDosMotivos(),
            new(_relogio, new ResolvedorFusoDeTeste()));
    }

    private LeituraDosCadastrosDosMotivosCitados CadastrosDosMotivos() => new(_motivos);

    private LeituraDosCadastrosDoCatalogoCitados CadastrosDoCatalogo() => new(_regras, _tiposDeAto, new(_dadosDoCandidato), new(_termos));

    private static LeituraDosCadastrosDasVagasCitados CadastrosDasVagasSemRegistro() => new(
        Substitute.For<IOfertaCursoReader>(),
        Substitute.For<IModalidadeReader>(),
        Substitute.For<IReferenciaReservaDemograficaReader>(),
        Substitute.For<ICondicaoAtendimentoReader>(),
        Substitute.For<IRecursoAcessibilidadeReader>(),
        Substitute.For<ITipoDeficienciaReader>(),
        Substitute.For<IBaseLegalDoFadaReader>());

    private static LeituraDosCadastrosDaConfiguracaoCitados CadastrosDaConfiguracaoSemRegistro() => new(
        Substitute.For<ITipoProcessoReader>(),
        Substitute.For<ITipoFaseReader>(),
        Substitute.For<ITipoBancaReader>(),
        Substitute.For<ICategoriaDocumentoReader>(),
        Substitute.For<ITipoEtapaReader>(),
        Substitute.For<IPesoAreaEnemReader>(),
        Substitute.For<ITipoDocumentoReader>());

    private static UnidadeView Unidade(string codigo) =>
        new(Guid.CreateVersion7(), codigo, codigo, codigo.ToLowerInvariant(), $"Unidade {codigo}", null, "ADMINISTRATIVA", false, null);

    private static RegraCatalogo Regra(string codigo, TipoRegra tipo) =>
        RegraCatalogo.Criar(codigo, "v1", tipo, JsonSerializer.SerializeToElement(new { }), JsonSerializer.SerializeToElement(Array.Empty<string>()), "base legal de teste");

    private static readonly Dictionary<Guid, ModeloDeDocumento> SemModelos = [];

    private static DomainError Erro(string codigo) => new(codigo, "Resposta do Geo (dublê de teste).");

    private Task<Result<CadastrosCitadosNoDocumento>> Ler(CodigosCitadosPorCadastro codigos) =>
        _leitura.LerAsync(codigos, SemModelos, CancellationToken.None);

    private void GeoResponde(string codigoIbge, Result<string> resposta) =>
        _geo.ConferirMunicipioAsync(codigoIbge, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(resposta);

    [Fact(DisplayName = "O relógio é lido uma só vez, e o instante dos cadastros é o dessa leitura")]
    public async Task Relogio_ELidoUmaSoVez()
    {
        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { TiposDeAto = ["AVISO", "RESULTADO"] });

        lidos.Value!.LidoEm.Should().Be(Agora);
        _relogio.Received(1).GetUtcNow();
    }

    [Fact(DisplayName = "O comando que já leu o instante o passa, e a leitura vale esse instante sem consultar o relógio")]
    public async Task InstanteJaLido_NaoConsultaORelogio()
    {
        InstanteDoComando jaLido = new(new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero), new DateOnly(2026, 12, 1));
        _tiposDeAto.ListarVigentesAsync(default!, default, default).ReturnsForAnyArgs([]);

        Result<CadastrosCitadosNoDocumento> lidos = await _leitura.LerAsync(SemCodigos with { TiposDeAto = ["AVISO"] }, SemModelos, jaLido, CancellationToken.None);

        lidos.Value!.LidoEm.Should().Be(jaLido.Instante);
        _relogio.DidNotReceive().GetUtcNow();
        await _tiposDeAto.Received(1).ListarVigentesAsync(Arg.Any<IReadOnlyCollection<string>>(), jaLido.Dia, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O tipo de ato vale no dia civil do fuso institucional, numa só consulta, e só os vigentes entram")]
    public async Task TipoDeAto_ValeNoDiaCivilDoFuso()
    {
        _tiposDeAto.ListarVigentesAsync(default!, default, default).ReturnsForAnyArgs([new TipoAtoPublicadoView("AVISO", "Aviso", false, false, false, false)]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { TiposDeAto = ["AVISO", "INEXISTENTE"] });

        lidos.Value!.Catalogo.TiposDeAto.Should().BeEquivalentTo("AVISO");
        await _tiposDeAto.Received(1).ListarVigentesAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "AVISO", "INEXISTENTE" })), DiaCivil, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem tipo de ato citado o catálogo de publicações não é consultado")]
    public async Task SemTipoDeAtoCitado_NaoConsultaOCatalogo()
    {
        await Ler(SemCodigos);

        await _tiposDeAto.DidNotReceiveWithAnyArgs().ListarVigentesAsync(default!, default, default);
    }

    [Fact(DisplayName = "A falha do fuso institucional é falha da leitura, antes de qualquer cadastro")]
    public async Task FusoNaoReconhecido_EFalha()
    {
        LeituraDosCadastrosCitados leitura = new(
            _unidades, _geo, CadastrosDoCatalogo(),
            CadastrosDaConfiguracaoSemRegistro(),
            CadastrosDasVagasSemRegistro(),
            CadastrosDosMotivos(),
            new(_relogio, new ResolvedorFusoIndisponivelDeTeste()));

        Result<CadastrosCitadosNoDocumento> lidos = await leitura.LerAsync(SemCodigos with { Unidades = ["CEPS"] }, SemModelos, CancellationToken.None);

        lidos.IsFailure.Should().BeTrue();
        await _unidades.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }

    [Fact(DisplayName = "O vocabulário de dados do desempate é lido uma vez, quando o documento cita a condição sobre dado, e traz os dados do catálogo")]
    public async Task DadosDoDesempate_SaoLidosQuandoARegraECitada()
    {
        _dadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(CenarioDosCriteriosDeDesempate.DadosDoCatalogo());
        _regras.ListarPorReferenciasAsync(default!, default).ReturnsForAnyArgs([Regra(RegraDeDesempate.CondicaoSobreDado.Codigo(), TipoRegra.CriterioDesempate)]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Regras = [(RegraDeDesempate.CondicaoSobreDado.Codigo(), "v1")] });

        lidos.Value!.Catalogo.DadosDoDesempate.Keys.Should().Equal("PROFESSOR_RURAL");
        await _dadosDoCandidato.Received(1).ListarAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem a condição sobre dado citada, o vocabulário de dados não é consultado e fica vazio")]
    public async Task DadosDoDesempate_NaoSaoLidosSemAregraCitada()
    {
        _regras.ListarPorReferenciasAsync(default!, default).ReturnsForAnyArgs([Regra(RegraDeDesempate.MaiorIdade.Codigo(), TipoRegra.CriterioDesempate)]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Regras = [(RegraDeDesempate.MaiorIdade.Codigo(), "v1")] });

        lidos.Value!.Catalogo.DadosDoDesempate.Should().BeEmpty();
        await _dadosDoCandidato.DidNotReceiveWithAnyArgs().ListarAsync(default);
    }

    [Fact(DisplayName = "Os dados da coleta e as versões de termo citados chegam aos cadastros lidos, no instante único da leitura")]
    public async Task DadosDaColetaEVersoesDeTermo_ChegamAosCadastros()
    {
        _dadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(CenarioDosCriteriosDeDesempate.DadosDoCatalogo());
        _termos.ListarVersoesPorCodigoENumeroAsync(default!, default).ReturnsForAnyArgs(
            [new VersaoTermoConsentimentoView(TermoDaConsulta, VersaoDaConsulta, "CONSULTA_DE_DADOS", 2, new ConteudoDaVersaoDoTermo("Consulta", "Autorizo.", "Lei 12.711/2012", new string('a', 64)))]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { DadosDoCandidato = ["PROFESSOR_RURAL", "INEXISTENTE"], VersoesDeTermo = [("CONSULTA_DE_DADOS", 2)] });

        lidos.Value!.Catalogo.DadosDoCandidato.Keys.Should().Equal("PROFESSOR_RURAL");
        lidos.Value.Catalogo.VersoesDeTermo.Keys.Should().Equal(("CONSULTA_DE_DADOS", 2));
        lidos.Value.Catalogo.VersoesDeTermo[("CONSULTA_DE_DADOS", 2)].TermoId.Should().Be(TermoDaConsulta);
        lidos.Value.Catalogo.VersoesDeTermo[("CONSULTA_DE_DADOS", 2)].VersaoId.Should().Be(VersaoDaConsulta);
        lidos.Value.LidoEm.Should().Be(Agora);
    }

    [Fact(DisplayName = "A coleta e o desempate que citam dado leem o catálogo de dados uma só vez, e o desempate recebe o mesmo vocabulário de antes")]
    public async Task ColetaEDesempateJuntos_LeemOCatalogoUmaVez()
    {
        _dadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(CenarioDosCriteriosDeDesempate.DadosDoCatalogo());
        _regras.ListarPorReferenciasAsync(default!, default).ReturnsForAnyArgs([Regra(RegraDeDesempate.CondicaoSobreDado.Codigo(), TipoRegra.CriterioDesempate)]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with
        {
            Regras = [(RegraDeDesempate.CondicaoSobreDado.Codigo(), "v1")],
            DadosDoCandidato = ["PROFESSOR_RURAL"],
        });

        lidos.Value!.Catalogo.DadosDoDesempate.Keys.Should().Equal("PROFESSOR_RURAL");
        lidos.Value.Catalogo.DadosDoCandidato.Keys.Should().Equal("PROFESSOR_RURAL");
        await _dadosDoCandidato.Received(1).ListarAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O documento sem dado e sem termo citados não consulta o catálogo de dados nem o de termos")]
    public async Task SemDadoESemTermo_NaoConsultaNenhum()
    {
        await Ler(SemCodigos);

        await _dadosDoCandidato.DidNotReceiveWithAnyArgs().ListarAsync(default);
        await _termos.DidNotReceiveWithAnyArgs().ListarVersoesPorCodigoENumeroAsync(default!, default);
    }

    [Fact(DisplayName = "As unidades citadas são lidas numa só chamada e ficam pelo código, e a que o cadastro não tem viva fica fora")]
    public async Task Unidades_SaoLidasNumaSoChamadaEFicamPeloCodigo()
    {
        UnidadeView ceps = Unidade("CEPS");
        _unidades.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([ceps]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Unidades = ["CEPS", "EXTINTA"] });

        lidos.Value!.Unidades.Keys.Should().Equal("CEPS");
        lidos.Value.Unidades["CEPS"].OrigemId.Should().Be(ceps.Id);
        await _unidades.Received(1).ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "CEPS", "EXTINTA" })), Arg.Any<CancellationToken>());
        await _unidades.DidNotReceiveWithAnyArgs().ObterPorCodigoAsync(default!, default);
    }

    [Fact(DisplayName = "A unidade que o domínio recusa copiar é falha da leitura")]
    public async Task Unidade_QueODominioRecusa_EFalhaDaLeitura()
    {
        _unidades.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([Unidade("RUIM") with { CidadeNome = "Marabá" }, Unidade("CEPS")]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Unidades = ["RUIM", "CEPS"] });

        lidos.IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "As regras do catálogo são lidas numa só chamada pelos pares de código e versão, com o tipo e a referência que o processo congela")]
    public async Task Regras_SaoLidasNumaSoChamadaPelosPares()
    {
        RegraCatalogo regra = Regra("CONTAGEM", TipoRegra.ConvencaoContagemPrazo);
        _regras.ListarPorReferenciasAsync(default!, default).ReturnsForAnyArgs([regra]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Regras = [("CONTAGEM", "v1"), ("OUTRA", "v1")] });

        lidos.Value!.Catalogo.Regras.Keys.Should().Equal(("CONTAGEM", "v1"));
        lidos.Value.Catalogo.Regras[("CONTAGEM", "v1")].Should().Be(new RegraDoCatalogoCitada(TipoRegra.ConvencaoContagemPrazo, regra.Referencia(), regra.DeclaracaoDaRegra));
        (string Codigo, string Versao)[] pedidas = [("CONTAGEM", "v1"), ("OUTRA", "v1")];
        await _regras.Received(1).ListarPorReferenciasAsync(Arg.Is<IReadOnlyCollection<(string Codigo, string Versao)>>(c => c.SequenceEqual(pedidas)), Arg.Any<CancellationToken>());
        await _regras.DidNotReceiveWithAnyArgs().ObterAsync(default!, default!, default);
    }

    [Fact(DisplayName = "Sem regra nem unidade citada, o catálogo de regras e o de unidades não são consultados")]
    public async Task SemRegraNemUnidadeCitada_NaoConsultaOsCadastros()
    {
        await Ler(SemCodigos);

        await _regras.DidNotReceiveWithAnyArgs().ListarPorReferenciasAsync(default!, default);
        await _unidades.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }

    [Fact(DisplayName = "O município que o Geo conhece fica pelo código, conferido na UF do prefixo do código IBGE")]
    public async Task Municipio_ConhecidoFicaPeloCodigoNaUfDoPrefixo()
    {
        GeoResponde("1504208", Result<string>.Success("Marabá"));

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Localidade = "1504208" });

        lidos.Value!.Localidades["1504208"].Should().Be(LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value);
        lidos.Value.Localidades["1504208"].Uf.Should().Be("PA");
        await _geo.Received(1).ConferirMunicipioAsync("1504208", "PA", Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O município que o Geo diz não existir fica fora do dicionário sem falhar a leitura")]
    public async Task Municipio_InexistenteFicaFora()
    {
        GeoResponde("1599999", Result<string>.Failure(Erro(ConferenciaEnderecoGeoErrorCodes.MunicipioNaoEncontrado)));

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Localidade = "1599999" });

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Localidades.Should().BeEmpty();
        lidos.Value.LocalidadeNaoConferida.Should().BeNull();
    }

    [Fact(DisplayName = "O município que o Geo diz ser de outra UF que a do prefixo do código é resposta inconsistente do Geo, e não município inexistente")]
    public async Task Municipio_DeOutraUf_ContaComoGeoQueNaoRespondeu()
    {
        GeoResponde("1504208", Result<string>.Failure(Erro(ConferenciaEnderecoGeoErrorCodes.MunicipioDivergente)));

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Localidade = "1504208" });

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Localidades.Should().BeEmpty();
        lidos.Value.LocalidadeNaoConferida!.Code.Should().Be(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel);
    }

    [Fact(DisplayName = "O nome que o Geo devolve e o domínio recusa conta como Geo que não respondeu, e não como município inexistente")]
    public async Task Municipio_ComNomeQueODominioRecusa_ContaComoGeoQueNaoRespondeu()
    {
        GeoResponde("1504208", Result<string>.Success(" "));

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Localidade = "1504208" });

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Localidades.Should().BeEmpty();
        lidos.Value.LocalidadeNaoConferida!.Code.Should().Be(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel);
    }

    [Theory(DisplayName = "O código IBGE sem a forma de município fica fora do dicionário sem consultar o Geo")]
    [InlineData("9904208")]
    [InlineData("15042")]
    [InlineData("15A4208")]
    public async Task Municipio_SemFormaDeMunicipio_NaoVaiAoGeo(string codigoIbge)
    {
        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Localidade = codigoIbge });

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Localidades.Should().BeEmpty();
        lidos.Value.LocalidadeNaoConferida.Should().BeNull();
        await _geo.DidNotReceiveWithAnyArgs().ConferirMunicipioAsync(default!, default!, default);
    }

    [Fact(DisplayName = "O Geo fora do ar deixa a localidade fora do dicionário e não impede a leitura nem as outras partes")]
    public async Task Geo_Indisponivel_NaoImpedeALeitura()
    {
        GeoResponde("1504208", Result<string>.Failure(Erro(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel)));
        _unidades.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([Unidade("CEPS")]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Localidade = "1504208", Unidades = ["CEPS"] });

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Localidades.Should().BeEmpty();
        lidos.Value.LocalidadeNaoConferida!.Code.Should().Be(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel);
        lidos.Value.Unidades.Should().ContainKey("CEPS");
    }

    [Fact(DisplayName = "Qualquer outro erro do Geo deixa a localidade fora do dicionário e guarda a causa: o que ele não confirmou nunca fica aprovado")]
    public async Task Geo_ComErroDesconhecido_DeixaALocalidadeForaComACausa()
    {
        GeoResponde("1504208", Result<string>.Failure(Erro("ConferenciaEnderecoGeo.ErroDeTeste")));

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with { Localidade = "1504208" });

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Localidades.Should().BeEmpty();
        lidos.Value.LocalidadeNaoConferida!.Code.Should().Be(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel);
    }

    [Fact(DisplayName = "Os motivos citados vão ao catálogo numa só consulta para o documento inteiro, e o ativo entra pelo tipo de decisão e pelo código")]
    public async Task Motivos_SaoLidosNumaSoConsulta()
    {
        MotivoDeDecisao legivel = MotivoDeDecisao.Criar(new CamposDoMotivo(
            "ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL", "Descrição de teste", FundamentoIsencao.CadastroUnico.Codigo(), SentidoDoMotivo.Favoravel)).Value!;
        _motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([legivel]);

        Result<CadastrosCitadosNoDocumento> lidos = await Ler(SemCodigos with
        {
            Motivos = [("DOCUMENTO_LEGIVEL", "ISENCAO_DA_TAXA"), ("RENDA_COMPROVADA", "ISENCAO_DA_TAXA")],
        });

        lidos.Value!.MotivosDeDecisao.Keys.Should().Equal(("ISENCAO_DA_TAXA", "DOCUMENTO_LEGIVEL"));
        await _motivos.Received(1).ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<(string Codigo, string? Complemento)>>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem motivo citado o catálogo de motivos não é consultado")]
    public async Task SemMotivoCitado_NaoConsultaOCatalogoDeMotivos()
    {
        await Ler(SemCodigos);

        await _motivos.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }
}
