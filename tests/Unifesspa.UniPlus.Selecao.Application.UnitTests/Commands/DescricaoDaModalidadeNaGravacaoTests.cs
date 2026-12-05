namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ModalidadeNaAplicacaoDoModeloDeTeste;

public sealed class DescricaoDaModalidadeNaGravacaoTests
{
    [Theory]
    [InlineData("item", true)]
    [InlineData("item", false)]
    [InlineData("pagina", true)]
    [InlineData("pagina", false)]
    [InlineData("termo", true)]
    [InlineData("termo", false)]
    public async Task Gravar_ModalidadeNaoOfertada_DescreveCadastroVivo(string posicao, bool cadastrado)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        if (cadastrado) CadastrarModalidades(cenario);
        ModeloFormularioView modelo = ModeloNaPosicao(cenario, posicao, ["AC_PCD"]);
        FormularioDeTeste.GarantirFormulario(cenario.Processo, PapelDoFormularioDeTeste.Inscricao);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        Result resultado = await GravarAsync(cenario, modelo, repositorio, posicao);
        string valor = cadastrado ? "AC_PCD — Ampla concorrência, pessoa com deficiência" : "AC_PCD";
        resultado.Errors.Should().Contain(e => e.Error.Code == PredicadoDnfErrorCodes.ValorForaDoDominio && e.Error.Message.Contains($"'{valor}'", StringComparison.Ordinal));
        await cenario.Modalidades.Received(1).ListarVivosAsync(Arg.Any<CancellationToken>());
    }

    private static Task<Result> GravarAsync(CenarioDaAplicacaoDoModeloDeFormulario c, ModeloFormularioView modelo, IProcessoSeletivoRepository repo, string posicao) => posicao switch
    {
        "item" => DefinirDadosColetadosCommandHandler.Handle(new(c.Processo.Id, "INSCRICAO", modelo.Conteudo.Itens), repo, c.Dados, c.Modalidades, c.UnitOfWork, CancellationToken.None),
        "pagina" => DefinirFormularioCommandHandler.Handle(new(c.Processo.Id, "INSCRICAO", c.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.FaseId, null, true, modelo.Conteudo.Paginas), repo, c.Dados, c.Modalidades, c.UnitOfWork, CancellationToken.None),
        _ => DefinirTermosDoFormularioCommandHandler.Handle(new(c.Processo.Id, "INSCRICAO", modelo.Conteudo.Termos), repo, c.Dados, c.Modalidades, c.Termos, c.UnitOfWork, CancellationToken.None),
    };
}
