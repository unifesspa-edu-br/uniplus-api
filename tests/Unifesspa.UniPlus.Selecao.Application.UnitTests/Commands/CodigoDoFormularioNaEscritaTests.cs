namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O código do formulário fora do formato ou em branco é recusado no próprio código, junto das recusas independentes. O
/// código fora do formato que vem do caminho equivale a formulário inexistente. Em nenhum caso algo é gravado.
/// </summary>
public sealed class CodigoDoFormularioNaEscritaTests
{
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDadoCandidatoReader _catalogo = Substitute.For<IDadoCandidatoReader>();
    private readonly IProcessoSeletivoRepository _repository = Substitute.For<IProcessoSeletivoRepository>();
    private readonly ProcessoSeletivo _processo = ProcessoSeletivoConformeBuilder.Criar("PS Código", out Guid _);

    public CodigoDoFormularioNaEscritaTests() =>
        _repository.ObterParaMutacaoAsync(_processo.Id, Arg.Any<CancellationToken>()).Returns(_processo);

    [Theory(DisplayName = "Definir o formulário com código fora do formato é recusado e nada é gravado")]
    [InlineData("inscricao")]
    [InlineData("COM ESPACO")]
    [InlineData("_INICIA_COM_SUBLINHADO")]
    [InlineData("TERMINA_COM_SUBLINHADO_")]
    public async Task Definir_CodigoForaDoFormato_RecusaOCodigo(string codigo)
    {
        Result resultado = await DefinirAsync(codigo);

        resultado.Error!.Code.Should().Be(CodigoDoFormularioErrorCodes.FormatoInvalido);
        await ConferirQueLeuOCatalogoSemGravarAsync();
    }

    [Theory(DisplayName = "Definir o formulário com código em branco é recusado como código obrigatório")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Definir_CodigoEmBranco_RecusaOCodigo(string codigo)
    {
        Result resultado = await DefinirAsync(codigo);

        resultado.Error!.Code.Should().Be(CodigoDoFormularioErrorCodes.Obrigatorio);
        await ConferirQueLeuOCatalogoSemGravarAsync();
    }

    [Fact(DisplayName = "Definir o formulário com código de mais de sessenta caracteres é recusado")]
    public async Task Definir_CodigoComMaisDeSessentaCaracteres_RecusaOCodigo()
    {
        Result resultado = await DefinirAsync(new string('A', 61));

        resultado.Error!.Code.Should().Be(CodigoDoFormularioErrorCodes.FormatoInvalido);
    }

    [Fact]
    public async Task Definir_CodigoTituloEPaginaInvalidos_DevolveTodasAsRecusas()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir() with { Tipo = "invalido" };
        Result resultado = await DefinirFormularioCommandHandler.Handle(
            new(_processo.Id, "invalido", Guid.NewGuid(), new string('A', 301), true, [pagina]),
            _repository, _catalogo, Substitute.For<IModalidadeReader>(), _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("formularioCodigo", CodigoDoFormularioErrorCodes.FormatoInvalido),
            ("paginas[0].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio),
            ("titulo", EstruturaFormularioErrorCodes.TituloTamanho),
            ("faseId", FormularioProcessoErrorCodes.FaseForaDoCronograma));
        await ConferirQueLeuOCatalogoSemGravarAsync();
    }

    [Fact]
    public async Task Definir_CodigoInvalidoObrigatorioAusenteEPaginasRepetidas_AcumulaRecusas()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir();
        Result resultado = await DefinirFormularioCommandHandler.Handle(
            new(_processo.Id, "invalido", null, null, null, [pagina, pagina]),
            _repository, _catalogo, Substitute.For<IModalidadeReader>(), _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("formularioCodigo", CodigoDoFormularioErrorCodes.FormatoInvalido), ("obrigatorio", CodigosDeValidacao.Obrigatorio),
            ("paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoDuplicado), ("paginas[1].ordem", EstruturaFormularioErrorCodes.PaginaOrdemDuplicada),
            ("paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
    }

    [Fact]
    public async Task Definir_CodigoInvalidoEPaginasAusentes_RecusaLista()
    {
        Result resultado = await DefinirFormularioCommandHandler.Handle(
            new(_processo.Id, "invalido", null, null, true, null),
            _repository, _catalogo, Substitute.For<IModalidadeReader>(), _unitOfWork, CancellationToken.None);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("formularioCodigo", CodigoDoFormularioErrorCodes.FormatoInvalido), ("paginas", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Remover o formulário com código fora do formato é recusado como formulário inexistente e nada é gravado")]
    public async Task Remover_CodigoForaDoFormato_RecusaOCodigo()
    {
        Result resultado = await RemoverFormularioCommandHandler.Handle(
            new RemoverFormularioCommand(_processo.Id, "inscricao"), _repository, _catalogo, _unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(FormularioProcessoErrorCodes.NaoEncontrado);
        resultado.Error.Message.Should().NotContain("inscricao");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Definir os itens com código fora do formato é recusado como formulário inexistente e nada é gravado")]
    public async Task DefinirItens_CodigoForaDoFormato_RecusaComoInexistente()
    {
        Result resultado = await DefinirDadosColetadosCommandHandler.Handle(
            new DefinirDadosColetadosCommand(_processo.Id, "inscricao", []), _repository, _catalogo, Substitute.For<Unifesspa.UniPlus.Configuracao.Contracts.IModalidadeReader>(), _unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(FormularioProcessoErrorCodes.NaoEncontrado);
        resultado.Error.Message.Should().NotContain("inscricao");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Remover formulário inexistente recusa sem repetir o código e nada é gravado")]
    public async Task Remover_FormularioInexistente_NaoRepeteOCodigo()
    {
        Result resultado = await RemoverFormularioCommandHandler.Handle(
            new RemoverFormularioCommand(_processo.Id, "COMPLEMENTAR_X"), _repository, _catalogo, _unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(FormularioProcessoErrorCodes.NaoEncontrado);
        resultado.Error.Message.Should().NotContain("COMPLEMENTAR_X");
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Definir os itens com código inexistente ou fora do formato recusa sem repetir o código")]
    [InlineData("COMPLEMENTAR_X")]
    [InlineData("complementar-x")]
    public async Task DefinirItens_CodigoInexistenteOuForaDoFormato_NaoRepeteOCodigo(string codigo)
    {
        Result resultado = await DefinirDadosColetadosCommandHandler.Handle(
            new DefinirDadosColetadosCommand(_processo.Id, codigo, []), _repository, _catalogo, Substitute.For<Unifesspa.UniPlus.Configuracao.Contracts.IModalidadeReader>(), _unitOfWork, CancellationToken.None);

        resultado.Error!.Code.Should().Be(FormularioProcessoErrorCodes.NaoEncontrado);
        resultado.Error.Message.Should().NotContain(codigo);
    }

    private Task<Result> DefinirAsync(string codigo) =>
        DefinirFormularioCommandHandler.Handle(
            new DefinirFormularioCommand(_processo.Id, codigo, null, null, true, []), _repository, _catalogo, Substitute.For<Unifesspa.UniPlus.Configuracao.Contracts.IModalidadeReader>(), _unitOfWork, CancellationToken.None);

    private async Task ConferirQueLeuOCatalogoSemGravarAsync()
    {
        await _catalogo.Received(1).ListarAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private async Task ConferirQueNadaFoiLidoNemGravadoAsync()
    {
        await _catalogo.DidNotReceive().ListarAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
