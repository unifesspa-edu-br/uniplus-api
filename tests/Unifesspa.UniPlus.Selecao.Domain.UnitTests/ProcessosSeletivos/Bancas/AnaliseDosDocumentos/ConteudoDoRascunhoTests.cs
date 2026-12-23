namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConteudoDoRascunhoTests
{
    private const string Legivel = "arquivo_legivel";
    private const string Assinado = "documento_assinado";
    private static readonly string[] Aplicaveis = [Legivel, Assinado];
    private static readonly DateTimeOffset Antes = new(2027, 1, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Agora = Antes.AddHours(1);
    private static readonly Guid[] Envio = [Guid.CreateVersion7()];
    private static readonly Guid[] Reenvio = [Guid.CreateVersion7(), Envio[0]];

    private static readonly ConteudoDoRascunho Salvo = new(Guid.CreateVersion7(), EscolhaDaListaId: null,
        [new(Legivel, RespostaDaConferencia.Atendido, Antes, Envio)]);

    [Fact]
    public void Com_ItemNovo_FicaComOInstanteEOEnvioEOsOutrosComoEstavam()
    {
        MudancaNoRascunho mudanca = Aplicar(new MarcacaoInformada(Assinado, "NAO_ATENDIDO")).Value!;

        mudanca.Mudou.Should().BeTrue();
        mudanca.Conteudo.RascunhoId.Should().Be(Salvo.RascunhoId);
        mudanca.Conteudo.Marcacoes.Should().Equal(
            Salvo.Marcacoes[0], new(Assinado, RespostaDaConferencia.NaoAtendido, Agora, Reenvio));
    }

    [Fact]
    public void NaLista_OutraEscolha_FicaSoComOsItensQueContinuam()
    {
        Guid escolha = Guid.CreateVersion7();
        ConteudoDoRascunho dois = Salvo with { Marcacoes = [Salvo.Marcacoes[0], new(Assinado, RespostaDaConferencia.Atendido, Antes, Envio)] };

        ConteudoDoRascunho naLista = dois.NaLista(escolha, [Assinado]);

        naLista.EscolhaDaListaId.Should().Be(escolha);
        naLista.Marcacoes.Should().Equal(dois.Marcacoes[1]);
    }

    [Fact(DisplayName = "Na mesma lista nada muda: a resposta do item que a pessoa não vê também fica")]
    public void NaLista_MesmaEscolha_FicaComoEstava() => Salvo.NaLista(null, []).Should().BeSameAs(Salvo);

    [Fact]
    public void Com_RespostaNula_Desmarca()
    {
        MudancaNoRascunho mudanca = Aplicar(new MarcacaoInformada(Legivel, null)).Value!;

        mudanca.Mudou.Should().BeTrue();
        mudanca.Conteudo.Marcacoes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(Legivel, "ATENDIDO")]
    [InlineData(Assinado, null)]
    public void Com_OQueJaEstaGravado_NaoMudaNemTrocaOInstante(string chave, string? resposta)
    {
        MudancaNoRascunho mudanca = Aplicar(new MarcacaoInformada(chave, resposta)).Value!;

        mudanca.Mudou.Should().BeFalse();
        mudanca.Conteudo.Marcacoes.Should().Equal(Salvo.Marcacoes);
    }

    [Fact]
    public void Com_ItemQueDeixouDeValerParaOCadastro_NaoFica()
    {
        MudancaNoRascunho mudanca = Salvo.Com([new(Assinado, "ATENDIDO")], [Assinado], [], Agora, Reenvio).Value!;

        mudanca.Conteudo.Marcacoes.Should().ContainSingle().Which.Chave.Should().Be(Assinado);
    }

    [Fact]
    public void Com_RepeticaoQuandoUmItemDeixouDeValer_ContaComoMudanca()
    {
        ConteudoDoRascunho comOsDois = Salvo.Com([new(Assinado, "ATENDIDO")], Aplicaveis, [], Agora, Reenvio).Value!.Conteudo;

        MudancaNoRascunho mudanca = comOsDois.Com([new(Assinado, "ATENDIDO")], [Assinado], [], Agora.AddHours(1), Reenvio).Value!;

        (mudanca.Mudou, mudanca.Conteudo.Marcacoes.Single().Chave, mudanca.Conteudo.Marcacoes.Single().MarcadaEm)
            .Should().Be((true, Assinado, Agora));
    }

    [Fact]
    public void Com_ItemQueQuemGravaNaoVeAgora_MantemAMarcacaoDele()
    {
        MudancaNoRascunho mudanca = Salvo.Com([new(Assinado, "ATENDIDO")], [Assinado], [Legivel], Agora, Reenvio).Value!;

        mudanca.Conteudo.Marcacoes.Select(static marcacao => marcacao.Chave).Should().Equal(Legivel, Assinado);
    }

    [Fact]
    public void Com_ListaVazia_ExigeUmaMarcacao() =>
        Recusas(Aplicar()).Should().Equal(("marcacoes", CodigosDeValidacao.Obrigatorio));

    [Fact]
    public void Com_ChaveEstranhaRepetidaERespostaDesconhecida_RecusaTodas() =>
        Recusas(Aplicar(new("laudo_presente", "ATENDIDO"), new(Legivel, "TALVEZ"), new(Legivel, null), new(null, null))).Should().Equal(
            ("marcacoes[0].chave", ConferenciaDaBancaErrorCodes.MarcacaoNaoSeAplica),
            ("marcacoes[1].resposta", ConferenciaDaBancaErrorCodes.RespostaInvalida),
            ("marcacoes[2].chave", ConferenciaDaBancaErrorCodes.MarcacaoRepetida),
            ("marcacoes[3].chave", CodigosDeValidacao.Obrigatorio));

    [Fact]
    public void Com_MaisMarcacoesQueOLimite_RecusaSemConferirUmaAUma() =>
        Recusas(Aplicar([.. Enumerable.Range(0, ConteudoCifradoDasMarcacoes.MaximoDeRespostas + 1)
            .Select(static _ => new MarcacaoInformada(Legivel, "ATENDIDO"))]))
            .Should().Equal(("marcacoes", ConferenciaDaBancaErrorCodes.ListaAcimaDoLimite));

    private static Result<MudancaNoRascunho> Aplicar(params MarcacaoInformada[] mudancas) =>
        Salvo.Com(mudancas, Aplicaveis, [], Agora, Reenvio);

    private static IEnumerable<(string?, string)> Recusas(Result<MudancaNoRascunho> resultado) =>
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code));
}
