namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDosTermosDaConvocacao;

public sealed class GravacaoDosTermosDaConvocacaoTests
{
    [Fact]
    public async Task Gravar_HabilitacaoComModalidadeDaConvocacao_GravaTermoECondicao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView modelo = ModeloComTermo(cenario, PapelDoFormularioDeTeste.Habilitacao);
        IReadOnlyList<TermoExigidoInput> termos = Obrigatorio(modelo.Conteudo.Termos);
        Result resultado = await Gravar(cenario, PapelDoFormularioDeTeste.Habilitacao, termos);
        resultado.IsSuccess.Should().BeTrue();
        cenario.Processo.TermosExigidos.Single().Codigo.Should().Be("CONSULTA");
        PredicadoDnf exibicao = Obrigatorio(cenario.Processo.TermosExigidos.Single().Exibicao);
        exibicao.Clausulas.Single().Condicoes.Single().Dado.Should().Be("MODALIDADE_CONVOCACAO");
    }

    [Fact]
    public async Task Gravar_InscricaoComModalidadeDaConvocacao_RecusaSemAlterarTermosOuPersistir()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView modelo = ModeloComTermo(cenario, PapelDoFormularioDeTeste.Inscricao);
        IReadOnlyList<TermoExigidoInput> termos = Obrigatorio(modelo.Conteudo.Termos);
        TermoExigidoInput anterior = termos[0] with { Regras = Obrigatorio(termos[0].Regras) with { Exibicao = null } };
        (await Gravar(cenario, PapelDoFormularioDeTeste.Inscricao, [anterior])).IsSuccess.Should().BeTrue();
        Unifesspa.UniPlus.Selecao.Domain.Entities.TermoExigidoFormulario[] termosAnteriores = cenario.Processo.TermosExigidos.ToArray();
        cenario.UnitOfWork.ClearReceivedCalls();
        Result resultado = await Gravar(cenario, PapelDoFormularioDeTeste.Inscricao, termos);
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("termos[0].regras.exibicao[0][0].dado");
        erro.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
        cenario.Processo.TermosExigidos.Should().Equal(termosAnteriores);
        cenario.Processo.TermosExigidos.Single().Exibicao.Should().BeNull();
        await cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Gravar_TermosForaDaOrdem_ApontaPosicaoEnviada()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        TermoExigidoInput termo = Obrigatorio(ModeloComTermo(cenario, PapelDoFormularioDeTeste.Inscricao).Conteudo.Termos)[0];
        TermoExigidoInput semCondicao = termo with { Codigo = "OUTRO", Ordem = 0, Regras = Obrigatorio(termo.Regras) with { Exibicao = null } };
        Result resultado = await Gravar(cenario, PapelDoFormularioDeTeste.Inscricao, [termo with { Ordem = 1 }, semCondicao]);
        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("termos[0].regras.exibicao[0][0].dado");
    }

    [Fact]
    public async Task Regravar_HabilitacaoCriadaPorModelo_TrocaVersaoEOrdemMantendoCondicao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView modelo = ModeloComTermo(cenario, PapelDoFormularioDeTeste.Habilitacao);
        TermoExigidoInput original = Obrigatorio(modelo.Conteudo.Termos)[0];
        TermoExigidoInput outro = original with { Codigo = "OUTRO", Ordem = 1, Regras = Obrigatorio(original.Regras) with { Exibicao = null } };
        modelo = modelo with { Conteudo = modelo.Conteudo with { Termos = [original, outro] } };
        (await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao, modelo)).IsSuccess.Should().BeTrue();
        Guid novaVersao = Guid.NewGuid();
        CadastrarNovaVersao(cenario, original, novaVersao);
        TermoExigidoInput atualizado = original with { Ordem = 1, Termo = Obrigatorio(original.Termo) with { VersaoId = novaVersao } };
        Result resultado = await Gravar(cenario, PapelDoFormularioDeTeste.Habilitacao, [outro with { Ordem = 0 }, atualizado]);
        resultado.IsSuccess.Should().BeTrue();
        cenario.Processo.TermosExigidos.Single(t => t.Codigo == "CONSULTA").VersaoId.Should().Be(novaVersao);
        cenario.Processo.TermosExigidos.OrderBy(t => t.Ordem).Select(t => t.Codigo).Should().Equal("OUTRO", "CONSULTA");
        cenario.Processo.TermosExigidos.Single(t => t.Codigo == "CONSULTA").DadosCitados.Should().Contain("MODALIDADE_CONVOCACAO");
    }

    private static void CadastrarNovaVersao(CenarioDaAplicacaoDoModeloDeFormulario cenario, TermoExigidoInput original, Guid novaVersao)
    {
        VersaoDoTermoInput termo = Obrigatorio(original.Termo);
        Assert.NotNull(termo.TermoId);
        Assert.NotNull(termo.VersaoId);
        Guid termoId = termo.TermoId.GetValueOrDefault();
        Guid versaoId = termo.VersaoId.GetValueOrDefault();
        ConteudoDaVersaoDoTermo conteudo = new("Consulta", "Autorizo.", "Base legal", new string('b', 64));
        cenario.Termos.ListarVersoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([
            new VersaoTermoConsentimentoView(termoId, versaoId, "CONSULTA", 1, conteudo),
            new VersaoTermoConsentimentoView(termoId, novaVersao, "CONSULTA", 2, conteudo)]);
    }

    [Theory]
    [InlineData(PapelDoFormularioDeTeste.Inscricao)]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao)]
    public async Task Gravar_CondicaoCitaDadoInexistente_RecusaUmaVezNoTermo(PapelDoFormularioDeTeste papel)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView modelo = ModeloComTermo(cenario, papel);
        IReadOnlyList<TermoExigidoInput> termos = Obrigatorio(modelo.Conteudo.Termos);
        ExibicaoEObrigatoriedadeInput regras = Obrigatorio(termos[0].Regras);
        TermoExigidoInput termo = termos[0] with { Regras = regras with { Exibicao = [[new CondicaoPrecondicaoInput("INEXISTENTE", "IGUAL", JsonSerializer.SerializeToElement(true))]] } };
        Result resultado = await Gravar(cenario, papel, [termo]);
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("termos[0].regras.exibicao[0][0].dado");
        erro.Error.Code.Should().Be("PredicadoDnf.DadoDesconhecido");
    }

    [Theory]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, "MODALIDADE_CONVOCACAO")]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, "MODALIDADE_CONVOCACAO")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, "INEXISTENTE")]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, "INEXISTENTE")]
    public async Task GravarEAplicarModelo_MesmoFormularioETermo_ProduzemMesmoResultado(PapelDoFormularioDeTeste papel, string dado)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView modelo = ModeloComDado(cenario, papel, dado);
        ModeloFormularioView inicial = modelo with { Conteudo = modelo.Conteudo with { Termos = [] } };
        (await cenario.AplicarAsync(papel, inicial)).IsSuccess.Should().BeTrue();
        IReadOnlyList<TermoExigidoInput> termos = Obrigatorio(modelo.Conteudo.Termos);
        Result direto = await Gravar(cenario, papel, termos);
        Result<AplicacaoDeModeloDto> aplicado = await cenario.AplicarAsync(papel, modelo);
        direto.IsSuccess.Should().Be(papel == PapelDoFormularioDeTeste.Habilitacao && dado == "MODALIDADE_CONVOCACAO");
        direto.IsSuccess.Should().Be(aplicado.IsSuccess);
        direto.Errors.Select(static erro => erro.Error.Code).Should().Equal(aplicado.Errors.Select(static erro => erro.Error.Code));
        foreach (FieldError erro in direto.Errors)
            aplicado.Errors.Should().Contain(outro => outro.Error.Code == erro.Error.Code && outro.Error.Message.StartsWith(erro.Error.Message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(PapelDoFormularioDeTeste.Inscricao)]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao)]
    public async Task GravarEAplicarModelo_DerivadoSemRegra_RecusamPorMotivosDiferentes(PapelDoFormularioDeTeste papel)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView modelo = ModeloComDado(cenario, papel, "FLAG_SEM_REGRA");
        ModeloFormularioView inicial = modelo with { Conteudo = modelo.Conteudo with { Termos = [] } };
        (await cenario.AplicarAsync(papel, inicial)).IsSuccess.Should().BeTrue();
        Result direto = await Gravar(cenario, papel, Obrigatorio(modelo.Conteudo.Termos));
        Result<AplicacaoDeModeloDto> aplicado = await cenario.AplicarAsync(papel, modelo);
        direto.Errors.Select(static erro => erro.Error.Code).Should().Equal("GrafoFormulario.CitaDadoNaoConhecido");
        aplicado.Errors.Select(static erro => erro.Error.Code).Should().Equal("AplicacaoDeModelo.DerivadoSemRegra");
    }

    [Fact]
    public async Task GravarEAplicarModelo_ErrosIndependentesEmTermosDiferentes_AplicacaoAcumulaRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView modelo = ModeloComTermo(cenario, PapelDoFormularioDeTeste.Inscricao);
        IReadOnlyList<TermoExigidoInput> termos = Obrigatorio(modelo.Conteudo.Termos);
        TermoExigidoInput segundo = termos[0] with { Codigo = "OUTRO", Ordem = 1 };
        TermoExigidoInput primeiro = segundo with { Codigo = "PRIMEIRO", Ordem = null, Regras = Obrigatorio(segundo.Regras) with { Exibicao = null } };
        modelo = modelo with { Conteudo = modelo.Conteudo with { Termos = [primeiro, segundo] } };
        ModeloFormularioView inicial = modelo with { Conteudo = modelo.Conteudo with { Termos = [] } };
        (await cenario.AplicarAsync(PapelDoFormularioDeTeste.Inscricao, inicial)).IsSuccess.Should().BeTrue();
        termos = Obrigatorio(modelo.Conteudo.Termos);
        Result direto = await Gravar(cenario, PapelDoFormularioDeTeste.Inscricao, termos);
        Result<AplicacaoDeModeloDto> aplicado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Inscricao, modelo);
        direto.Errors.Should().HaveCount(2);
        aplicado.Errors.Should().Contain(erro => erro.Field != null && erro.Field.Contains("termos[0]", StringComparison.Ordinal));
        aplicado.Errors.Should().Contain(erro => erro.Field == null && erro.Error.Message.Contains("o termo 'OUTRO'", StringComparison.Ordinal));
    }

    private static ModeloFormularioView ModeloComDado(CenarioDaAplicacaoDoModeloDeFormulario cenario, PapelDoFormularioDeTeste papel, string dado)
    {
        ModeloFormularioView modelo = ModeloComTermo(cenario, papel);
        if (dado == "MODALIDADE_CONVOCACAO") return modelo;
        IReadOnlyList<TermoExigidoInput> termos = Obrigatorio(modelo.Conteudo.Termos);
        TermoExigidoInput termo = termos[0];
        ExibicaoEObrigatoriedadeInput regras = Obrigatorio(termo.Regras);
        CondicaoPrecondicaoInput condicao = new(dado, "IGUAL", JsonSerializer.SerializeToElement(true));
        return modelo with { Conteudo = modelo.Conteudo with { Termos = [termo with { Regras = regras with { Exibicao = [[condicao]] } }] } };
    }

    private static T Obrigatorio<T>(T? valor) where T : class
    {
        Assert.NotNull(valor);
        return valor;
    }

    private static Task<Result> Gravar(CenarioDaAplicacaoDoModeloDeFormulario cenario, PapelDoFormularioDeTeste papel, IReadOnlyList<TermoExigidoInput> termos)
    {
        FormularioDeTeste.GarantirFormulario(cenario.Processo, papel);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        return DefinirTermosDoFormularioCommandHandler.Handle(new(cenario.Processo.Id, papel == PapelDoFormularioDeTeste.Inscricao ? "INSCRICAO" : "HABILITACAO", termos), repositorio,
            cenario.Dados, cenario.Modalidades, cenario.Termos, cenario.UnitOfWork, CancellationToken.None);
    }
}
