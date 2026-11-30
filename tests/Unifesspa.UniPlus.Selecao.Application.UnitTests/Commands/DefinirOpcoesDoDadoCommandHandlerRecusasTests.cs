namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class DefinirOpcoesDoDadoCommandHandlerTests
{
    [Theory(DisplayName = "Opção com código ou rótulo ausente, nulo, vazio ou em branco é recusada no campo, com o código próprio, junto da outra")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_OpcaoSemCodigoNemRotulo_AcumulaOsDoisCampos(string? valor)
    {
        ProcessoSeletivo processo = CriarProcesso();
        DefinirOpcoesDoDadoCommand comando = new(processo.Id, "CATEGORIA_RENDA_MEMBRO_FAMILIA", [new(valor, valor), new("RURAL", null)]);

        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(
            comando, CriarRepositorio(processo), CriarReader(), Substitute.For<IUnitOfWork>(), CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido),
            ("opcoes[0].rotulo", OpcoesDoDadoErrorCodes.RotuloInvalido),
            ("opcoes[1].rotulo", OpcoesDoDadoErrorCodes.RotuloInvalido));
    }

    [Fact]
    public async Task Handle_CodigoInvalidoEOrigemIncompativel_LeCatalogoERecusaNaOrdem()
    {
        ProcessoSeletivo processo = CriarProcesso();
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(new(processo.Id, "DADO_INEXISTENTE", [new("", "x")]),
            CriarRepositorio(processo), reader, unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido), ("dadoCodigo", OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel));
        await reader.Received(1).ObterPorCodigoAsync("DADO_INEXISTENTE", Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RotuloInvalidoECodigoRepetido_RecusaNaOrdem()
    {
        Result resultado = await ExecutarAsync([new("A", "A"), new("A", "")]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("opcoes[1].rotulo", OpcoesDoDadoErrorCodes.RotuloInvalido), ("opcoes[1].codigo", OpcoesDoDadoErrorCodes.CodigoRepetido));
    }

    [Fact]
    public async Task Handle_DoisCodigosInvalidos_NaoAcusaRepeticao()
    {
        Result resultado = await ExecutarAsync([new("", "A"), new("", "B")]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido), ("opcoes[1].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido));
    }

    [Fact]
    public async Task Handle_CodigoInvalido_SuspendeComparacaoDaMaximaComOpcoes()
    {
        Result resultado = await ExecutarAsync([new("A", "A"), new("", "B")], 0, 2);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("opcoes[1].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido));
    }

    [Fact]
    public async Task Handle_CodigoInvalidoEIntervaloInvertido_ComparaMinimaEMaxima()
    {
        Result resultado = await ExecutarAsync([new("", "B")], 3, 2);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido), ("quantidadeMinimaDeEscolhas", OpcoesDoDadoErrorCodes.QuantidadeMinimaMaiorQueMaxima));
    }

    [Fact]
    public async Task Handle_CodigoInvalidoEReferencia_SuspendeConferenciaDaReferencia()
    {
        ProcessoSeletivo processo = CriarProcesso();
        PrepararRegras(processo);
        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(new(processo.Id, "CATEGORIA_RENDA_MEMBRO_FAMILIA", [new("", "B")]),
            CriarRepositorio(processo), CriarReader(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido));
    }

    [Fact]
    public async Task Handle_EnemComCodigoInvalidoEAnoInvalido_RecusaNaPosicaoRecebida()
    {
        ProcessoSeletivo processo = CriarProcesso();
        processo.DefinirClassificacao(ClassificacaoEnemLocal()).IsSuccess.Should().BeTrue();
        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(new(processo.Id, EdicaoDoEnem.Dado, [new("", "x"), new("20x6", "y")]),
            CriarRepositorio(processo), await ReaderDoEnemAsync(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido), ("opcoes[1].codigo", EdicoesDoEnemErrorCodes.AnoDaEdicaoInvalido));
    }

    [Fact]
    public async Task Handle_EnemNaoPermitidoEReferencia_RecusaNaOrdem()
    {
        ProcessoSeletivo processo = CriarProcesso();
        processo.DefinirRegrasDerivacao([ConfiguracaoDerivacaoDado.Criar("RESULTADO", [RegraDerivacaoConfigurada.Criar(0, "SIM",
            [CondicaoRegraDerivacao.Criar(0, EdicaoDoEnem.Dado, Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { "2024" })).Value!]).Value!]).Value!])
            .IsSuccess.Should().BeTrue();
        Result resultado = await DefinirOpcoesDoDadoCommandHandler.Handle(new(processo.Id, EdicaoDoEnem.Dado, [new("2025", "2025")]),
            CriarRepositorio(processo), await ReaderDoEnemAsync(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("opcoes", OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada), ("dadoCodigo", EdicoesDoEnemErrorCodes.ConfiguracaoNaoPermitida));
    }

}
