namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class DadoAusenteNasAlteracoesTests
{
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact]
    public async Task Descritivo_DadoAusente_AcumulaRecusasEInexistencia()
    {
        Result resultado = await AtualizarDadoCandidatoCommandHandler.Handle(
            new(Guid.NewGuid(), "", null, "INVALIDO"), _dados, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", DadoCandidatoErrorCodes.NomeObrigatorio), ("descricao", DadoCandidatoErrorCodes.DescricaoObrigatoria),
            ("componenteExibicao", DadoCandidatoErrorCodes.ComponenteExibicaoInvalido), (null, DadoCandidatoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Correcao_DadoAusente_AcumulaTextosEInexistencia()
    {
        Result resultado = await CorrigirValorDominioCommandHandler.Handle(
            new(Guid.NewGuid(), "A", new string('x', DadoValorDominio.DescricaoMaxLength + 1), new string('x', DadoValorDominio.OrientacaoMaxLength + 1)),
            _dados, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("descricao", DadoValorDominioErrorCodes.DescricaoTamanho), ("orientacao", DadoValorDominioErrorCodes.OrientacaoTamanho),
            (null, DadoCandidatoErrorCodes.NaoEncontrado));
        Result semDescricao = await CorrigirValorDominioCommandHandler.Handle(new(Guid.NewGuid(), "A", null, null), _dados, _unitOfWork, CancellationToken.None);
        semDescricao.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((null, DadoCandidatoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Definicao_DadoAusente_AcumulaProtecaoEInexistencia()
    {
        AlteracaoConferidaDoDado alteracoes = new(_dados, Substitute.For<IPrecedenciaFaseRepository>(),
            Substitute.For<IModeloFormularioRepository>(), Substitute.For<IModalidadeRepository>(), _unitOfWork);
        DefinicaoDoDadoInput definicao = new("FASE_INEXISTENTE", "INVALIDO", "", "INVALIDO", "INVALIDO", "INVALIDO", "INVALIDO", "INVALIDO", "INVALIDO");
        Result resultado = await AlterarDefinicaoDoDadoCandidatoCommandHandler.Handle(new(Guid.NewGuid(), definicao), alteracoes, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("dominio", DadoCandidatoErrorCodes.DominioInvalido), ("cardinalidade", DadoCandidatoErrorCodes.CardinalidadeInvalida),
            ("fonteValores", DadoCandidatoErrorCodes.FonteValoresInvalida), ("formato", DadoCandidatoErrorCodes.FormatoInvalido),
            ("pontoResolucao", DadoCandidatoErrorCodes.PontoResolucaoInvalido), ("escopo", DadoCandidatoErrorCodes.EscopoInvalido), ("classificacaoProtecao", DadoCandidatoErrorCodes.ClassificacaoProtecaoInvalida),
            ("finalidadeTratamento", DadoCandidatoErrorCodes.FinalidadeTratamentoObrigatoria),
            ("hipoteseLegal", DadoCandidatoErrorCodes.HipoteseLegalInvalida), (null, DadoCandidatoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Definicao_DadoAusenteEPedidoValido_RetornaSomenteInexistencia()
    {
        AlteracaoConferidaDoDado alteracoes = new(_dados, Substitute.For<IPrecedenciaFaseRepository>(),
            Substitute.For<IModeloFormularioRepository>(), Substitute.For<IModalidadeRepository>(), _unitOfWork);
        DefinicaoDoDadoInput definicao = new("INSCRICAO", "PESSOAL", "Finalidade", "CUMPRIMENTO_OBRIGACAO_LEGAL");
        Result resultado = await AlterarDefinicaoDoDadoCandidatoCommandHandler.Handle(new(Guid.NewGuid(), definicao), alteracoes, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((null, DadoCandidatoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Definicao_DadoAusenteEPontoVazio_NaoRecusaPonto()
    {
        AlteracaoConferidaDoDado alteracoes = new(_dados, Substitute.For<IPrecedenciaFaseRepository>(),
            Substitute.For<IModeloFormularioRepository>(), Substitute.For<IModalidadeRepository>(), _unitOfWork);
        DefinicaoDoDadoInput definicao = new(" ", "PESSOAL", "Finalidade", "CUMPRIMENTO_OBRIGACAO_LEGAL");
        Result resultado = await AlterarDefinicaoDoDadoCandidatoCommandHandler.Handle(new(Guid.NewGuid(), definicao), alteracoes, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((null, DadoCandidatoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Descritivo_DadoExistente_NaoRepeteRecusas()
    {
        DadoCandidato dado = new CatalogoDeDadosBuilder().Construir().Dados.First();
        _dados.ObterPorIdAsync(dado.Id, Arg.Any<CancellationToken>()).Returns(dado);
        Result resultado = await AtualizarDadoCandidatoCommandHandler.Handle(new(dado.Id, "", null, "INVALIDO"), _dados, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("nome", DadoCandidatoErrorCodes.NomeObrigatorio), ("descricao", DadoCandidatoErrorCodes.DescricaoObrigatoria),
            ("componenteExibicao", DadoCandidatoErrorCodes.ComponenteExibicaoInvalido));
    }

    [Fact]
    public async Task Descritivo_DadoAusenteEPedidoValido_RetornaSomenteInexistencia()
    {
        Result resultado = await AtualizarDadoCandidatoCommandHandler.Handle(new(Guid.NewGuid(), "Nome", "Descrição", null), _dados, _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((null, DadoCandidatoErrorCodes.NaoEncontrado));
    }
}
