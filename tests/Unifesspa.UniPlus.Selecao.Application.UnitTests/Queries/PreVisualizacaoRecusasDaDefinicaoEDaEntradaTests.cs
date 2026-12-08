namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PreVisualizacaoRecusasDaDefinicaoEDaEntradaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_DefinicaoRecusadaComOuSemOcorrenciaRepetida_InformaTodas(bool repetida)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de teste");
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("AUSENTE", 0).ComRotulo("Ausente").Construir()]).IsSuccess.Should().BeTrue();
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([]));
        Dictionary<string, IReadOnlyList<OcorrenciaSimuladaInput>> grupos = new() { ["GRUPO"] = [new("A", null), new("A", null)] };
        Result<PreVisualizacaoDoProcessoDto> resultado = await PreVisualizarProcessoSeletivoQueryHandler.Handle(
            new(processo.Id, new(null, repetida ? grupos : null, null, null)), repositorio, catalogo, Substitute.For<IModalidadeReader>(), CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(repetida
            ? [("formularios[0].itens[36].dadoCodigo", "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado"),
                ("grupos.GRUPO[1].id", PreVisualizarProcessoSeletivoQueryHandler.OcorrenciaInvalida)]
            : [("formularios[0].itens[36].dadoCodigo", "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado")]);
    }
}
