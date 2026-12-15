namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class DefinirEnvioComOCadastroEmAnaliseTests
{
    private static Task<Result> DefinirAsync(ProcessoSeletivo processo, bool? permite)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        IReadOnlyList<PaginaDoFormularioInput> paginas =
        [
            EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir(),
            EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").ComTitulo("Revisão e aceite").Construir(),
        ];
        return DefinirFormularioCommandHandler.Handle(
            new DefinirFormularioCommand(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), null, null, true, paginas)
            { PermiteEnviarComOCadastroEmAnalise = permite }, repository, Substitute.For<IDadoCandidatoReader>(),
            Substitute.For<IModalidadeReader>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ComDeclaracao_GravaEProjetaOValor(bool permite)
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        Result resultado = await DefinirAsync(processo, permite);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.PermiteEnviarComOCadastroEmAnalise.Should().Be(permite);
        ProjecaoDaColeta.ProjetarFormularios(processo, QuantidadesDeTeste.Nenhuma).Single().PermiteEnviarComOCadastroEmAnalise.Should().Be(permite);
    }

    [Fact]
    public async Task Handle_SemDeclaracao_RetiraAAnteriorEProjetaNulo()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        (await DefinirAsync(processo, false)).IsSuccess.Should().BeTrue();
        Result resultado = await DefinirAsync(processo, null);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.PermiteEnviarComOCadastroEmAnalise.Should().BeNull();
        ProjecaoDaColeta.ProjetarFormularios(processo, QuantidadesDeTeste.Nenhuma).Single().PermiteEnviarComOCadastroEmAnalise.Should().BeNull();
    }
}
