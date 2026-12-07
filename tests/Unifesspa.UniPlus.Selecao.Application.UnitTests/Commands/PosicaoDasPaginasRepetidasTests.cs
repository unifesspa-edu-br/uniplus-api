namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PosicaoDasPaginasRepetidasTests
{
    [Theory]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao)]
    [InlineData(PapelDoFormularioDeTeste.Inscricao)]
    public async Task Handle_PaginasRepetidasEmOrdemInvertida_ApontaCitacaoEnviada(PapelDoFormularioDeTeste papel)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out Guid fase);
        PaginaDoFormularioInput citante = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 2).ComTitulo("Dados")
            .ExibidaQuando([[new CondicaoPrecondicaoInput("EXTERNO", "IGUAL", System.Text.Json.JsonSerializer.SerializeToElement(true))]]).Construir();
        PaginaDoFormularioInput outra = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 1).ComTitulo("Dados").Construir();
        PaginaDoFormularioInput inicio = EntradaDaPaginaDoFormularioDeTeste.Secao("INICIO", 0).ComTitulo("Início").Construir();
        PaginaDoFormularioInput revisao = EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 3, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir();
        Result resultado = await DefinirAsync(processo, papel, fase, [citante, outra, inicio, revisao]);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("paginas[0].exibicao[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            ("paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoDuplicado),
            ("paginas[0].exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoDeIntegracao));
    }

    private static Task<Result> DefinirAsync(ProcessoSeletivo processo, PapelDoFormularioDeTeste papel, Guid fase, PaginaDoFormularioInput[] paginas)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        DadoCandidatoView externo = CatalogoDoConjuntoBasico.Dados[0] with { Codigo = "EXTERNO", Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Integracao) };
        reader.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. CatalogoDoConjuntoBasico.Dados, externo]);
        return DefinirFormularioCommandHandler.Handle(new(processo.Id, papel.Codigo(), fase, null, true, paginas), repository, reader,
            Substitute.For<IModalidadeReader>(), Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }
}
