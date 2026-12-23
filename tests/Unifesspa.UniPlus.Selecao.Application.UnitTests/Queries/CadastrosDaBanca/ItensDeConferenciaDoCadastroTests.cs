namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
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
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.DadosPessoaisConsultar);
        if (escola is not null) cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, escola);
        Guid versao = cenario.Publicar(Item("assinatura", 1), DeEscolaPublica);

        (await ItensAsync(cenario, versao)).Should().Equal(vem ? ["assinatura", "escola"] : ["assinatura"]);
    }

    [Fact]
    public async Task Abrir_ItemSobreDadoSemPermissao_NaoVemNemTemARespostaLida()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.DadosPessoaisConsultar);
        cenario.Processo.Responder(CenarioDosDadosAnalisados.CorOuRaca, "PARDA");
        Guid versao = cenario.Publicar(DePessoaParda);

        (await ItensAsync(cenario, versao)).Should().BeEmpty();

        await cenario.Processo.Respostas.DidNotReceiveWithAnyArgs().LerAsync(default!, default!, default);
    }

    [Fact]
    public async Task Abrir_ItemSobreDadoSensivelComPermissao_Vem()
    {
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.DadosSensiveisConsultar);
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
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.DadosPessoaisConsultar);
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
        CenarioDaConsultaDosCadastros cenario = Cenario(PermissaoSelecao.DadosPessoaisConsultar);
        cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PUBLICA");
        DomainError falha = new("uniplus.teste.fuso_indisponivel", "O fuso institucional não está disponível.");
        cenario.Processo.Fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(falha));
        Guid versao = cenario.Publicar(Item("assinatura", 1), DeEscolaPublica);

        Result<CadastroAbertoDto> aberto = await cenario.AbrirAsync(cenario.Receber(versao, cenario.Designacao, "LB_PPI").Avaliacao.Id);

        aberto.IsFailure.Should().BeTrue();
        aberto.Error.Should().Be(falha);
    }

    private static CenarioDaConsultaDosCadastros Cenario(params PermissaoSelecao[] sobreOsDados) =>
        new([PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar, .. sobreOsDados]);

    private static async Task<string[]> ItensAsync(CenarioDaConsultaDosCadastros cenario, Guid versao, string modalidade = "LB_PPI")
    {
        CadastroRecebido cadastro = cenario.Receber(versao, cenario.Designacao, modalidade);
        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;
        return [.. aberto.ItensDeConferencia.Select(static item => item.Chave)];
    }
}
