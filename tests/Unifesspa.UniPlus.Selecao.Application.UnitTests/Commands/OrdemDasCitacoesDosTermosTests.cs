namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OrdemDasCitacoesDosTermosTests
{
    [Fact]
    public async Task Handle_TermoRecusadoAntesDoValido_OrdenaCitacoesPelaEntrada()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = CenarioDosTermosDaConvocacao.Cenario();
        TermoExigidoInput termo = CenarioDosTermosDaConvocacao.ModeloComTermo(cenario, PapelDoFormularioDeTeste.Inscricao).Conteudo.Termos![0];
        FormularioDeTeste.GarantirFormulario(cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        Result resultado = await DefinirTermosDoFormularioCommandHandler.Handle(
            new(cenario.Processo.Id, "INSCRICAO", [termo with { Ordem = null }, termo with { Codigo = "OUTRO", Ordem = 1 }]),
            repositorio, cenario.Dados, cenario.Modalidades, cenario.Termos, cenario.UnitOfWork, CancellationToken.None);
        resultado.Errors.Where(erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior)
            .Select(erro => erro.Field).Should().Equal("termos[0].regras.exibicao[0][0].dado", "termos[1].regras.exibicao[0][0].dado");
    }
}
