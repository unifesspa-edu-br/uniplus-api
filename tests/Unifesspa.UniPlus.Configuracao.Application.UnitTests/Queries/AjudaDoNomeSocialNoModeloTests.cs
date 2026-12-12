namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class AjudaDoNomeSocialNoModeloTests
{
    [Fact]
    public async Task Handle_ModeloDeInscricao_ApresentaOrientacoes()
    {
        FormularioApresentado formulario = await CenarioDeAjudaNoModelo.ApresentarAsync(DeclaracaoDoFormulario.DaInscricao);
        CampoApresentado pergunta = formulario.Coleta.Itens.Single(static i => i.DadoCodigo == "DESEJA_NOME_SOCIAL");
        pergunta.Apresentacao.Ajuda.Should().Be("Nome social é o nome pelo qual a pessoa travesti ou transexual se identifica e é reconhecida socialmente (Decreto nº 8.727/2016). Não é apelido. Selecione “Não” se esse não for o seu caso.");
        pergunta.AjudaDaOpcaoSim.Should().Be("Confirmo que sou uma pessoa travesti ou transexual, identificada e reconhecida socialmente assim.");
        pergunta.ValoresSelecionaveis.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ModeloDeOutraFase_PreservaAjudaGravada()
    {
        FormularioApresentado formulario = await CenarioDeAjudaNoModelo.ApresentarAsync(new(false, true));
        CampoApresentado pergunta = formulario.Coleta.Itens.Single();
        pergunta.Apresentacao.Ajuda.Should().Be("Ajuda gravada.");
        pergunta.AjudaDaOpcaoSim.Should().BeNull();
        pergunta.ValoresSelecionaveis.Should().BeNull();
    }
}

internal static class CenarioDeAjudaNoModelo
{
    public static async Task<FormularioApresentado> ApresentarAsync(DeclaracaoDoFormulario declaracao)
    {
        ModeloFormulario modelo = Modelo(declaracao);
        IModeloFormularioRepository repositorio = Substitute.For<IModeloFormularioRepository>();
        repositorio.ObterPorIdParaLeituraAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns(_ => []);
        OpcoesDoCadastroInstitucional cadastro = new(Substitute.For<ICondicaoAtendimentoRepository>(), Substitute.For<IRecursoAcessibilidadeRepository>(),
            Substitute.For<ITipoDeficienciaRepository>(), Substitute.For<IBaseLegalDoFadaRepository>());
        Result<FormularioApresentado> resultado = await ObterFormularioApresentadoDoModeloQueryHandler.Handle(new(modelo.Id), repositorio, dados, cadastro,
            Substitute.For<ITermoConsentimentoRepository>(), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }

    private static ModeloFormulario Modelo(DeclaracaoDoFormulario declaracao)
    {
        PaginaDoModelo secao = new("DADOS", 0, TipoPaginaFormulario.Secao, null, "Dados", null, null, null);
        PaginaDoModelo revisao = new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);
        ItemDoModelo item = new("DESEJA_NOME_SOCIAL", 0, "DADOS", new ApresentacaoDoCampo("Nome social", TipoDeCampo.SimOuNao, "Ajuda gravada."),
            null, new RegrasDoCampo(null, Obrigatoriedade.Sempre, []));
        Result<ModeloFormulario> resultado = ModeloFormulario.Criar("MODELO_TESTE", new("Modelo", null, null), declaracao,
            new ConteudoDoModelo("Modelo", [secao, revisao], [item], [], [], []), DadosCalculadosDoCatalogo.Nenhum);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }
}
