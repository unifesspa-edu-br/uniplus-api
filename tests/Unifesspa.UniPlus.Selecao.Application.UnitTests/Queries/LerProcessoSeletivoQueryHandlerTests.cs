namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LerProcessoSeletivoQueryHandlerTests
{
    private const string Localidade = """{"localidade":{"codigoIbge":"1504208","nome":"Marabá","uf":"PA","fusoHorario":"America/Belem"}}""";

    [Theory(DisplayName = "Sem a localidade publicada legível, quem não configura recebe a identificação com a localidade vazia, nunca erro nem 404")]
    [InlineData("""{"tipoProcesso":{}}""")]
    [InlineData("""{"localidade":{"codigoIbge":1,"nome":"x","uf":"PA"}}""")]
    [InlineData("""{"localidade":"Marabá"}""")]
    [InlineData("{ não é json")]
    [InlineData("[]")]
    public async Task LocalidadePublicadaIlegivel_DevolveIdentificacaoSemLocalidade(string envelope)
    {
        (ProcessoSeletivoDto? dto, _) = await LerSemConfigurarAsync(envelope);

        dto.Should().NotBeNull();
        dto!.Localidade.Should().Be(new LocalidadeRegenteDto(string.Empty, string.Empty, string.Empty));
    }

    [Fact(DisplayName = "Quem não configura recebe a localidade da versão publicada, e não a da configuração viva")]
    public async Task LocalidadePublicada_VemDoSnapshot()
    {
        (ProcessoSeletivoDto? dto, ProcessoSeletivo processo) = await LerSemConfigurarAsync(Localidade.Replace("1504208", "1500107", StringComparison.Ordinal));

        dto!.Localidade.CodigoIbge.Should().Be("1500107").And.NotBe(processo.Localidade!.CodigoIbge);
        processo.ProvaPresencial.Should().NotBeNull();
        dto.ProvaPresencial.Should().BeNull();
    }

    [Fact(DisplayName = "Quem não configura não recebe o cadastro de reserva da configuração viva, só a identificação")]
    public async Task QuemNaoConfigura_NaoRecebeOCadastroDeReserva()
    {
        (ProcessoSeletivoDto? dto, ProcessoSeletivo processo) = await LerSemConfigurarAsync(Localidade);

        processo.CadastroDeReserva.Chamadas.Should().NotBeEmpty();
        dto!.CadastroDeReserva.Should().BeEmpty();
    }

    [Fact(DisplayName = "Processo inexistente recusa com o código de processo seletivo não encontrado")]
    public async Task ProcessoInexistente_RecusaComProcessoNaoEncontrado()
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((ProcessoSeletivo?)null);
        repositorio.ObterEstadoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((EstadoDoProcesso?)null);

        Result<ProcessoSeletivoDto> resultado = await LerProcessoSeletivoQueryHandler.Handle(
            new LerProcessoSeletivoQuery(Guid.CreateVersion7()), repositorio,
            Substitute.For<ICertameDivulgadoRepository>(), Substitute.For<IVerificadorDeAcesso>(),
            QuantidadesDeTeste.LeitorDoCatalogo(), Substitute.For<IRegistroCodecsEnvelope>(), CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "Quem não configura recebe a identificação sem consultar o catálogo nem o envelope, mesmo que o envelope não possa ser lido")]
    public async Task QuemNaoConfigura_NaoDependeDoCatalogoNemDoEnvelope()
    {
        (ProcessoSeletivo processo, IProcessoSeletivoRepository repositorio) = ProcessoComDadoCitado(comVersaoVigente: true);
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        IRegistroCodecsEnvelope codecs = CodecsQueFalham();

        Result<ProcessoSeletivoDto> resultado = await LerAsync(processo, repositorio, ResultadoDoAcesso.IdentidadeIncompleta, catalogo, codecs);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Id.Should().Be(processo.Id);
        resultado.Value.Nome.Should().Be(processo.Identidade.Nome);
        resultado.Value.CadastroDeReserva.Should().BeEmpty();
        resultado.Value.RegrasDerivacao.Should().BeEmpty();
        await repositorio.DidNotReceiveWithAnyArgs().ObterVersaoAtualAsync(default, default);
        await catalogo.DidNotReceiveWithAnyArgs().ListarQuantidadesPorCodigoAsync(default!, default);
        codecs.DidNotReceiveWithAnyArgs().Reidratar(default!);
    }

    [Fact(DisplayName = "Quem configura continua recebendo a projeção completa do processo")]
    public async Task QuemConfigura_RecebeAProjecaoCompleta()
    {
        (ProcessoSeletivo processo, IProcessoSeletivoRepository repositorio) = ProcessoComDadoCitado(comVersaoVigente: false);

        Result<ProcessoSeletivoDto> resultado = await LerAsync(
            processo, repositorio, ResultadoDoAcesso.Permitido,
            QuantidadesDeTeste.LeitorDoCatalogo(("COR_RACA", QuantidadeDeValores.ValorUnico)), Substitute.For<IRegistroCodecsEnvelope>());

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.RegrasDerivacao.Should().ContainSingle();
        resultado.Value.CadastroDeReserva.Should().NotBeEmpty();
        resultado.Value.ProvaPresencial.Should().NotBeNull();
    }

    // O processo cita o dado COR_RACA numa condição de derivação; com versão vigente, a projeção completa leria o envelope
    // pelo codec, e sem ela, o catálogo. Assim a projeção completa, se rodasse para quem não configura, chamaria um dos dois.
    private static (ProcessoSeletivo Processo, IProcessoSeletivoRepository Repositorio) ProcessoComDadoCitado(bool comVersaoVigente)
    {
        ProcessoSeletivo processo = NovoProcessoComProvaECadastroDeReserva();
        CitarCorRacaNaDerivacao(processo);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        repositorio.ObterEstadoAsync(processo.Id, Arg.Any<CancellationToken>())
            .Returns(new EstadoDoProcesso(processo.UnidadeAdministradoraOrigemId, SituacaoDoProcessoSeletivo.Publicado, JaPublicado: true));
        if (comVersaoVigente)
        {
            repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(VersaoVigente(processo));
        }

        return (processo, repositorio);
    }

    private static ProcessoSeletivo NovoProcessoComProvaECadastroDeReserva()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS Leitura", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.CreateVersion7(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());
        processo.DefinirProvaPresencial(true, [new("1504208", "PA")], 100).IsSuccess.Should().BeTrue();
        processo.DefinirCadastroDeReserva([new(1, 2, "ASSUME_NA_MESMA_CHAMADA")]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static void CitarCorRacaNaDerivacao(ProcessoSeletivo processo)
    {
        CondicaoRegraDerivacao condicao = CondicaoRegraDerivacao.Criar(0, "COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!;
        RegraDerivacaoConfigurada regra = RegraDerivacaoConfigurada.Criar(0, "LB_PPI", [condicao]).Value!;
        processo.DefinirRegrasDerivacao([ConfiguracaoDerivacaoDado.Criar("REGIME_DE_VAGA", [regra]).Value!]).IsSuccess.Should().BeTrue();
    }

    private static VersaoConfiguracao VersaoVigente(ProcessoSeletivo processo) => VersaoConfiguracao.Abrir(
        processo.Id, new DocumentoCongelado([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64)),
        Guid.CreateVersion7(), "sub", DateTimeOffset.UnixEpoch);

    private static IRegistroCodecsEnvelope CodecsQueFalham()
    {
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Failure(new DomainError("Envelope.Ilegivel", "Envelope ilegível.")));
        return codecs;
    }

    private static Task<Result<ProcessoSeletivoDto>> LerAsync(
        ProcessoSeletivo processo, IProcessoSeletivoRepository repositorio, ResultadoDoAcesso acesso,
        IDadoCandidatoReader catalogo, IRegistroCodecsEnvelope codecs)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.PodeAsync(default!, default, default).ReturnsForAnyArgs(acesso);
        return LerProcessoSeletivoQueryHandler.Handle(
            new LerProcessoSeletivoQuery(processo.Id), repositorio, Substitute.For<ICertameDivulgadoRepository>(), verificador,
            catalogo, codecs, CancellationToken.None);
    }

    private static async Task<(ProcessoSeletivoDto? Dto, ProcessoSeletivo Processo)> LerSemConfigurarAsync(string envelope)
    {
        ProcessoSeletivo processo = NovoProcessoComProvaECadastroDeReserva();
        (IProcessoSeletivoRepository repositorio, ICertameDivulgadoRepository divulgacoes) = Repositorios(processo, envelope);
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.PodeAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.IdentidadeIncompleta);

        Result<ProcessoSeletivoDto> resultado = await LerProcessoSeletivoQueryHandler.Handle(
            new LerProcessoSeletivoQuery(processo.Id), repositorio, divulgacoes, verificador,
            QuantidadesDeTeste.LeitorDoCatalogo(), Substitute.For<IRegistroCodecsEnvelope>(), CancellationToken.None);
        return (resultado.Value, processo);
    }

    private static (IProcessoSeletivoRepository, ICertameDivulgadoRepository) Repositorios(ProcessoSeletivo processo, string envelope)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        repositorio.ObterEstadoAsync(processo.Id, Arg.Any<CancellationToken>())
            .Returns(new EstadoDoProcesso(processo.UnidadeAdministradoraOrigemId, SituacaoDoProcessoSeletivo.Publicado, JaPublicado: true));
        ICertameDivulgadoRepository divulgacoes = Divulgacao(repositorio, processo.Id, envelope);
        return (repositorio, divulgacoes);
    }

    private static ICertameDivulgadoRepository Divulgacao(IProcessoSeletivoRepository repositorio, Guid processoId, string envelope)
    {
        CertamePublicadoDto projecao = CertameDivulgadoDeTeste.Projecao(processoId);
        Guid ato = projecao.AtoCriadorId;
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            processoId,
            new DocumentoCongelado(Encoding.UTF8.GetBytes(envelope), "1.1", "canonical-json/sha256@v1", new string('a', 64)),
            ato, "user-conta-1", CertameDivulgadoDeTeste.Agora);
        CertameDivulgado divulgado = CertameDivulgadoDeTeste.Divulgado(processoId, projecao);
        ICertameDivulgadoRepository divulgacoes = Substitute.For<ICertameDivulgadoRepository>();
        divulgacoes.ObterParaLeituraAsync(processoId, Arg.Any<CancellationToken>()).Returns(divulgado);
        repositorio.ObterVersoesPorAtoCriadorAsync(Arg.Is<IReadOnlyCollection<Guid>>(a => a.Contains(ato)), Arg.Any<CancellationToken>())
            .Returns([versao]);
        return divulgacoes;
    }
}
