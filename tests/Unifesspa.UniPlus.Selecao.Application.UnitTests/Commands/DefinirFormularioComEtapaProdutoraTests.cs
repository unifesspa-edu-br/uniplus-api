namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class DefinirFormularioComEtapaProdutoraTests
{
    private static Task<Result> DefinirAsync(ProcessoSeletivo processo, string? etapaProdutora)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);

        return DefinirFormularioCommandHandler.Handle(
            new DefinirFormularioCommand(
                processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), null, null, true, PaginasValidas(), null, etapaProdutora),
            repository, Substitute.For<IDadoCandidatoReader>(), Substitute.For<IModalidadeReader>(),
            Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }

    private static IReadOnlyList<PaginaDoFormularioInput> PaginasValidas() =>
        [
            EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir(),
            EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").ComTitulo("Revisão e aceite").Construir(),
        ];

    [Fact]
    public async Task Handle_ComEtapaProdutora_GravaNoFormulario()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await DefinirAsync(processo, "producao");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.EtapaProdutoraChave.Should().Be("producao");
    }

    [Fact]
    public async Task Handle_RedefinirSemEtapaProdutora_RetiraAAnterior()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        (await DefinirAsync(processo, "producao")).IsSuccess.Should().BeTrue();

        Result resultado = await DefinirAsync(processo, null);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.EtapaProdutoraChave.Should().BeNull();
    }

    [Fact]
    public async Task Handle_EtapaProdutoraForaDoFormatoDeChave_RecusaNoCampoESemGravar()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await DefinirAsync(processo, "Etapa Errada");

        FieldError recusa = resultado.Errors.Should().ContainSingle().Which;
        recusa.Field.Should().Be("etapaProdutoraChave");
        recusa.Error.Code.Should().Be(ChaveLocal.CodigoDeErro);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao).Should().BeNull();
    }
}
