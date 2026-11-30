namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDaDefinicaoDasRegrasDeDerivacao;

/// <summary>
/// Cobertura do <see cref="DefinirRegrasDerivacaoCommandHandler"/>: o alvo derivado
/// com binding de regra, a semântica das condições <c>quando</c> contra o vocabulário e a oferta do
/// processo, a recusa das derivações que a oferta define, e a delegação estrutural ao agregado.
/// </summary>
public sealed class DefinirRegrasDerivacaoCommandHandlerTests
{
    [Theory]
    [InlineData(" MODALIDADE")]
    [InlineData("MODALIDADE ")]
    [InlineData("modalidade")]
    public async Task Handle_CodigoDeDadoDiferenteDoCatalogo_Recusa(string codigo)
    {
        ProcessoSeletivo processo = ProcessoBase();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new DefinirRegrasDerivacaoCommand(processo.Id,
            [new ConfiguracaoDerivacaoInput(codigo, [new RegraDerivacaoInput(0, null, "AC")])]));

        resultado.Error!.Code.Should().Be("ConfiguracaoDerivacaoDado.DadoDesconhecido");
        resultado.Error.Message.Should().NotContain(codigo);
        processo.RegrasDerivacao.Should().BeEmpty();
    }

    [Fact(DisplayName = "Processo inexistente retorna ProcessoSeletivo.NaoEncontrado")]
    public async Task Handle_ProcessoInexistente_RetornaNaoEncontrado()
    {
        Guid processoId = Guid.CreateVersion7();
        Mocks mocks = NovosMocks(processo: null, processoId);

        Result resultado = await HandleAsync(mocks, new DefinirRegrasDerivacaoCommand(processoId, []));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact(DisplayName = "Derivação válida (âncora + condicional) é aceita e persistida")]
    public async Task Handle_DerivacaoValida_DefineEPersiste()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);


        Result resultado = await HandleAsync(mocks, new DefinirRegrasDerivacaoCommand(processo.Id,
        [
            ConfigDerivado(
                new RegraDerivacaoInput(0, null, "AC"),
                new RegraDerivacaoInput(1, [[Condicao("COR_RACA", "IGUAL", "PRETA")]], "AC")),
        ]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.RegrasDerivacao.Should().ContainSingle(c => c.CodigoDado == Derivado);
        await mocks.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Dado alvo fora do vocabulário é recusado como desconhecido")]
    public async Task Handle_AlvoDesconhecido_Retorna422()
    {
        ProcessoSeletivo processo = ProcessoBase();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DefinirRegrasDerivacaoCommand command = new(processo.Id,
            [new ConfiguracaoDerivacaoInput("BOGUS", [new RegraDerivacaoInput(0, null, "AC")])]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ConfiguracaoDerivacaoDado.DadoDesconhecido");
    }

    [Fact(DisplayName = "Dado alvo declarado (não derivável) é recusado")]
    public async Task Handle_AlvoDeclarado_RetornaNaoDerivavel()
    {
        ProcessoSeletivo processo = ProcessoBase();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DefinirRegrasDerivacaoCommand command = new(processo.Id,
            [new ConfiguracaoDerivacaoInput("COR_RACA", [new RegraDerivacaoInput(0, null, "PRETA")])]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ConfiguracaoDerivacaoDado.DadoNaoDerivavel");
        resultado.Error.Message.Should().NotContain("COR_RACA");
    }

    [Theory(DisplayName = "O domínio do dado no catálogo decide a forma das regras: o booleano não contribui código e o categórico, mesmo de fonte não enumerável, contribui")]
    [InlineData(TipoDoDado.SimOuNao, null, null)]
    [InlineData(TipoDoDado.SimOuNao, "INDIGENA", "ConfiguracaoDerivacaoDado.ContribuicaoIncoerenteComODominio")]
    [InlineData(TipoDoDado.Opcao, null, "ConfiguracaoDerivacaoDado.ContribuicaoIncoerenteComODominio")]
    public async Task Handle_ContribuicaoConformeODominioDoDerivado_AceitaOuRecusa(TipoDoDado dominio, string? contribui, string? recusa)
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararDadoDerivado(mocks, dominio);
        DefinirRegrasDerivacaoCommand command = new(processo.Id,
            [new ConfiguracaoDerivacaoInput("INDIGENA_DECLARADO",
                [new RegraDerivacaoInput(0, [[Condicao("COR_RACA", "IGUAL", "INDIGENA")]], contribui)])]);

        Result resultado = await HandleAsync(mocks, command);

        (resultado.Error?.Code).Should().Be(recusa);
        resultado.Error?.Message.Should().NotContain("INDIGENA_DECLARADO");
    }

    private static void PrepararDadoDerivado(Mocks mocks, TipoDoDado dominio)
    {
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
        [
            .. VocabularioSeed(),
            DadoDerivadoDoCatalogo("INDIGENA_DECLARADO", "Indígena declarado", dominio, QuantidadeDeValores.ValorUnico, null, [], dominio == TipoDoDado.SimOuNao ? null : FonteValoresDado.UnidadesFederativas),
        ]));
    }

    [Theory(DisplayName = "Derivado de fonte global contribui valor do catálogo; o desativado é recusado como desativado e o desconhecido como fora do domínio")]
    [InlineData("EJA", null)]
    [InlineData("PROFICIENCIA", VinculoCatalogoErrorCodes.ValorDesativado)]
    [InlineData("XYZ", "RegrasDerivacaoDado.ContribuiForaDoDominio")]
    public async Task Handle_DerivadoDeFonteGlobal_ContribuiSoValorVigente(string contribui, string? recusa)
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
        [
            .. VocabularioSeed(),
            DadoDerivadoDoCatalogo(
                "FORMA_CONCLUSAO", "Forma de conclusão", TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, ["EJA", "PROFICIENCIA"],
                [new DadoValorDominioViewItem("EJA", "EJA", 0, true), new DadoValorDominioViewItem("PROFICIENCIA", "Proficiência", 1, false)], FonteValoresDado.Catalogo),
        ]));

        Result resultado = await HandleAsync(mocks, new DefinirRegrasDerivacaoCommand(processo.Id,
            [new ConfiguracaoDerivacaoInput("FORMA_CONCLUSAO", [new RegraDerivacaoInput(0, null, contribui)])]));

        resultado.Error?.Code.Should().Be(recusa, resultado.Error?.Message);
    }

    [Theory(DisplayName = "A modalidade do candidato e a opção pelas cotas da lei são recusadas na forma do código do dado")]
    [InlineData("MODALIDADE")]
    [InlineData("OPTOU_PELAS_COTAS_DA_LEI")]
    public async Task Handle_DerivacaoDaOferta_Recusa(string codigoDado)
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);

        Result resultado = await HandleAsync(mocks, new DefinirRegrasDerivacaoCommand(processo.Id,
            [new ConfiguracaoDerivacaoInput(codigoDado, [new RegraDerivacaoInput(0, null, "AC")])]));

        resultado.IsFailure.Should().BeTrue("as duas saem das modalidades ofertadas");
        resultado.Errors.Should().ContainSingle(e => e.Field == "configuracoes[0].codigoDado")
            .Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.DerivacaoDaOferta);
        resultado.Errors.Should().ContainSingle("o dado da oferta não é conferido contra o catálogo como alvo");
    }

    [Fact(DisplayName = "Com cota da lei ofertada, a derivação do operador pode citar o egresso que a oferta supre pela regra do sistema")]
    public async Task Handle_CitaOEgressoSuprido_Aceita()
    {
        ProcessoSeletivo processo = ProcessoComCotaDaLeiOfertada();
        processo.RegrasDerivacao.Should().BeEmpty("o processo não configura o egresso");
        Mocks mocks = NovosMocks(processo, processo.Id);

        Result resultado = await HandleAsync(mocks, new DefinirRegrasDerivacaoCommand(processo.Id,
            [ConfigDerivado(
                new RegraDerivacaoInput(0, null, "AC"),
                new RegraDerivacaoInput(1, [[Condicao(OrigemEscolar.DadoEgresso, "IGUAL", true)]], "AC_PCD"))]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact(DisplayName = "Condição 'quando' que cita dado não disponível na configuração é recusada")]
    public async Task Handle_QuandoCitaDadoIndisponivel_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);

        // BAIXA_RENDA existe no vocabulário mas não é coletado nem derivado neste processo.
        DefinirRegrasDerivacaoCommand command = new(processo.Id,
            [ConfigDerivado(new RegraDerivacaoInput(0, [[Condicao("BAIXA_RENDA", "IGUAL", true)]], "AC"))]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("PredicadoDnf.DadoNaoColetadoPeloProcesso");
    }

    [Fact(DisplayName = "Condição 'quando' com operador incompatível com o domínio do dado citado é recusada")]
    public async Task Handle_QuandoOperadorIncompativel_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);

        // COR_RACA é categórico: MAIOR_IGUAL não se aplica.
        DefinirRegrasDerivacaoCommand command = new(processo.Id,
            [ConfigDerivado(new RegraDerivacaoInput(0, [[Condicao("COR_RACA", "MAIOR_IGUAL", "PRETA")]], "AC"))]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("PredicadoDnf.OperadorIncompativelComDominio");
    }
}
