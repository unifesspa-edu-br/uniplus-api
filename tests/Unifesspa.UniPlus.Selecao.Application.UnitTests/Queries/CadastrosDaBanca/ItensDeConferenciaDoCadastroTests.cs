namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca.CenarioDaConsultaDosCadastros;

public sealed class ItensDeConferenciaDoCadastroTests
{
    private static readonly ItemDeConferencia DeEscolaPublica =
        Item("escola", 2, ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.Escola, Operador.Igual, "PUBLICA"));

    private static readonly ItemDeConferencia DePessoaParda =
        Item("cor", 3, ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.CorOuRaca, Operador.Igual, "PARDA"));

    [Fact]
    public async Task Abrir_ItensSemCondicao_VemNaOrdemDoEdital()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid versao = cenario.Publicar(Item("assinatura", 2), Item("legibilidade", 1));

        (await ItensAsync(cenario, versao)).Should().Equal("legibilidade", "assinatura");
    }

    [Theory]
    [InlineData("PUBLICA", true)]
    [InlineData("PRIVADA", false)]
    [InlineData(null, false)]
    public async Task Abrir_ItemComCondicao_SoVemQuandoElaEVerdadeira(string? escola, bool vem)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        if (escola is not null) cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, escola);
        Guid versao = cenario.Publicar(Item("assinatura", 1), DeEscolaPublica);

        (await ItensAsync(cenario, versao)).Should().Equal(vem ? ["assinatura", "escola"] : ["assinatura"]);
    }

    [Theory(DisplayName = "O item que também cita dado que a versão não coleta nem calcula só vem quando outra alternativa da condição se cumpre")]
    [InlineData("PUBLICA", true)]
    [InlineData("PRIVADA", false)]
    [InlineData(null, false)]
    public async Task Abrir_ItemComAlternativaSobreDadoForaDaVersao_SegueAOutraAlternativa(string? escola, bool vem)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        if (escola is not null) cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, escola);
        PredicadoDnf condicao = PredicadoDnf.CriarDeCondicoesAgrupadas([
            (0, Condicao(CenarioDosDadosAnalisados.Escola, "PUBLICA")), (1, Condicao(VinculoComAUnifesspaDeTeste.Codigo, true))]).Value!;
        Guid versao = cenario.Publicar(Item("vinculo", 1, condicao));

        (await ItensAsync(cenario, versao)).Should().Equal(vem ? ["vinculo"] : []);
    }

    [Fact(DisplayName = "O item que só depende de dado que a versão não coleta nem calcula não vem")]
    public async Task Abrir_ItemSoSobreDadoForaDaVersao_NaoVem()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid versao = cenario.Publicar(Item("assinatura", 1), Item("vinculo", 2, ExibicaoDeTeste.Quando(VinculoComAUnifesspaDeTeste.Codigo, Operador.Igual, true)));

        (await ItensAsync(cenario, versao)).Should().Equal("assinatura");
    }

    [Fact]
    public async Task Abrir_QuandoORegistroDoAcessoFalha_NaoLeNenhumaResposta()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid versao = cenario.Publicar(DePessoaParda);
        cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("registro"));

        await FluentActions.Awaiting(() => ItensAsync(cenario, versao)).Should().ThrowAsync<InvalidOperationException>();

        await cenario.Processo.Respostas.DidNotReceiveWithAnyArgs().LerDosEnviosAsync(default!, default!, default);
    }

    [Fact(DisplayName = "As respostas do item com condição e as dos documentos são lidas pelo identificador da avaliação")]
    public async Task Abrir_ItemComCondicao_LeAsRespostasPelaAvaliacao()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(DeEscolaPublica), cenario.Designacao);

        await cenario.AbrirAsync(cadastro.Avaliacao.Id);

        await cenario.Processo.Respostas.Received(2).LerDosEnviosAsync(
            Arg.Is<IReadOnlyCollection<RespostasDeEnvios>>(envios => envios.Single().Chave == cadastro.Avaliacao.Id),
            Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O item sobre resposta da habilitação vem quando ela foi enviada em qualquer convocação da inscrição")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Abrir_ItemSobreRespostaDaHabilitacao_ValeOEnvioDeQualquerConvocacao(bool nestaConvocacao)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid versao = cenario.Publicar(
            Item("renda", 1, ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA")));
        CadastroRecebido cadastro = cenario.Receber(versao, cenario.Designacao);
        cenario.EnviarHabilitacao(nestaConvocacao ? cadastro.Encaminhamento.ConvocacaoId : Guid.CreateVersion7(), "BAIXA");

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Select(static item => item.Chave).Should().Equal("renda");
        // Só os itens do cadastro leem documentos; a condição do item de conferência precisa apenas das respostas.
        await cenario.Envios.Received(1).ListarDocumentosAsync(
            Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O item sobre o vínculo ativo de graduação segue a resposta que o comprovante do envio guardou")]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(null, false)]
    public async Task Abrir_ItemSobreOVinculo_SegueOComprovante(bool? possuiVinculo, bool vem)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid versao = cenario.Publicar(Item("vinculo", 1, ExibicaoDeTeste.Quando(VinculoComAUnifesspaDeTeste.Codigo, Operador.Igual, true)));
        CadastroRecebido cadastro = cenario.Receber(versao, cenario.Designacao);
        cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA",
            possuiVinculo is { } possui ? new(possui, DateTimeOffset.UnixEpoch) : null);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Select(static item => item.Chave).Should().Equal(vem ? ["vinculo"] : []);
    }

    [Fact]
    public async Task Abrir_ItemSobreDadoSensivel_VemComAPermissaoDaBanca()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        cenario.Processo.Responder(CenarioDosDadosAnalisados.CorOuRaca, "PARDA");
        Guid versao = cenario.Publicar(DePessoaParda);

        (await ItensAsync(cenario, versao)).Should().Equal("cor");
    }

    [Theory]
    [InlineData("LB_PPI", true)]
    [InlineData("AC", false)]
    public async Task Abrir_ItemPelaModalidadeDaConvocacao_SegueADoCadastroSemPedirPermissaoDeDado(string modalidade, bool vem)
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid versao = cenario.Publicar(Item("renda", 1, BancasDaChamadaDeTeste.Convocado("LB_PPI")));

        (await ItensAsync(cenario, versao, modalidade)).Should().Equal(vem ? ["renda"] : []);
    }

    [Fact]
    public async Task Abrir_InscricaoQueNaoEstaEnviada_TrazSoOsItensSemCondicao()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PUBLICA").Situacao = SituacaoInscricao.Cancelada;
        Guid versao = cenario.Publicar(Item("assinatura", 1), DeEscolaPublica);

        (await ItensAsync(cenario, versao)).Should().Equal("assinatura");
    }

    [Fact]
    public async Task Abrir_ConfiguracaoRetificada_MantemOsItensDaVersaoDaChamada()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        Guid daChamada = cenario.Publicar(Item("assinatura", 1));
        cenario.Publicar(Item("outro", 1));

        (await ItensAsync(cenario, daChamada)).Should().Equal("assinatura");
    }

    [Fact]
    public async Task Abrir_ChamadaDaVersaoRetificada_TrazOsItensDela()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        cenario.Publicar(Item("assinatura", 1));

        (await ItensAsync(cenario, cenario.Publicar(Item("outro", 1)))).Should().Equal("outro");
    }

    [Fact]
    public async Task Abrir_QuandoAApuracaoDasRespostasFalha_DevolveAFalhaEmVezDeUmaListaIncompleta()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario();
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PUBLICA");
        DomainError falha = new("uniplus.teste.fuso_indisponivel", "O fuso institucional não está disponível.");
        cenario.Processo.Fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(falha));
        Guid versao = cenario.Publicar(Item("assinatura", 1), DeEscolaPublica);

        Result<CadastroAbertoDto> aberto = await cenario.AbrirAsync(cenario.Receber(versao, cenario.Designacao, "LB_PPI").Avaliacao.Id);

        aberto.IsFailure.Should().BeTrue();
        aberto.Error.Should().Be(falha);
    }

    private static CondicaoDnf Condicao(string dado, object valor) =>
        CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;

    private static CenarioDaConsultaDosCadastros Cenario() => new([PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar]);

    private static async Task<string[]> ItensAsync(CenarioDaConsultaDosCadastros cenario, Guid versao, string modalidade = "LB_PPI")
    {
        CadastroRecebido cadastro = cenario.Receber(versao, cenario.Designacao, modalidade);
        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;
        return [.. aberto.ItensDeConferencia.Select(static item => item.Chave)];
    }
}
