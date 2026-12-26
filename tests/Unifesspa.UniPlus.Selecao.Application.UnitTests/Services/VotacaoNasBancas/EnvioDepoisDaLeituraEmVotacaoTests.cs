namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EnvioDepoisDaLeituraEmVotacaoTests
{
    [Fact(DisplayName = "Um envio feito depois da leitura dos documentos recusa o voto, sem gravar")]
    public async Task Votar_EnvioDepoisDaLeitura_RecusaPelaVersaoSemGravar()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        Action enviar = PrepararEnvioNovo(caso);
        // O conteúdo é cifrado depois da leitura dos documentos e antes da conferência sob os bloqueios.
        caso.Cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<VotoEmClaro>(), Arg.Any<CancellationToken>()))
            .Do(_ => enviar());

        Result<VotoDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.VotarAsync(caso.Cadastro);

        resultado.Errors.Select(static recusa => recusa.Error.Code)
            .Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        await caso.Cenario.Atos.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Um envio feito depois da leitura dos documentos recusa o parecer da votação, sem gravar")]
    public async Task RegistrarParecer_EnvioDepoisDaLeitura_RecusaPelaVersaoSemGravar()
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await RegistroDoParecerDaVotacaoTests.DecididoAsync();
        Action enviar = PrepararEnvioNovo(caso);
        caso.Cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()))
            .Do(_ => enviar());
        caso.Cenario.Atos.Unidade.ClearReceivedCalls();

        Result<ParecerDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo);

        resultado.Errors.Select(static recusa => recusa.Error.Code)
            .Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        caso.Cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarParecer(default!);
        await caso.Cenario.Atos.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Theory(DisplayName = "Com a lista escolhida pela unidade, o voto só é recusado quando chega envio depois da leitura")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Votar_ComListaDaUnidade_SoRecusaQuandoChegaEnvio(bool envio)
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        EscolherLista(caso);
        Action enviar = PrepararEnvioNovo(caso);
        caso.Cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<VotoEmClaro>(), Arg.Any<CancellationToken>()))
            .Do(_ =>
            {
                if (envio) enviar();
            });

        Result<VotoDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.VotarAsync(
            caso.Cadastro, marcacoes: [new MarcacaoInformada("item_1", "ATENDIDO")]);

        resultado.Errors.Select(static recusa => recusa.Error.Code)
            .Should().Equal(envio ? [AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou] : []);
    }

    [Theory(DisplayName = "Com a lista escolhida pela unidade, o parecer da votação só é recusado quando chega envio depois da leitura")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RegistrarParecer_ComListaDaUnidade_SoRecusaQuandoChegaEnvio(bool envio)
    {
        (CenarioDeVotacaoDeTeste caso, Guid motivo) = await RegistroDoParecerDaVotacaoTests.DecididoAsync();
        EscolherLista(caso);
        Action enviar = PrepararEnvioNovo(caso);
        caso.Cenario.Cifrador.When(cifrador => cifrador.CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>()))
            .Do(_ =>
            {
                if (envio) enviar();
            });

        Result<ParecerDaVotacaoRegistradoDto> resultado = await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo);

        resultado.Errors.Select(static recusa => recusa.Error.Code)
            .Should().Equal(envio ? [AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou] : []);
    }

    private static void EscolherLista(CenarioDeVotacaoDeTeste caso) => caso.Cenario.Escolhas.Adicionar(EscolhaDaListaDeConferencia.Registrar(
        caso.Cenario.Processo.ProcessoId, caso.Cenario.Banca.Id, null,
        new ListaDeConferenciaCopiada(Guid.CreateVersion7(), "documentos", "Documentos",
            [new ItemDaListaCopiado(BancasDaChamadaDeTeste.Chave("item_1"), "Documento legível")]),
        CenarioDaConsultaDosCadastros.Pessoa, CenarioDaConsultaDosCadastros.Instante));

    // Cada envio emite mais um comprovante; a ação devolvida emite o seguinte.
    private static Action PrepararEnvioNovo(CenarioDeVotacaoDeTeste caso)
    {
        int emitidos = 1;
        caso.Cenario.Comprovantes.ContarComprovantesDasConvocacoesAsync(default, default).ReturnsForAnyArgs(
            _ => (IReadOnlyList<ComprovantesDoFormularioNaConvocacao>)
                [new(caso.Cadastro.Encaminhamento.ConvocacaoId, "HABILITACAO", emitidos)]);
        return () => emitidos++;
    }
}
