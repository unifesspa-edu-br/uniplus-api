namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static CadastroConcluidoDeTeste;

public sealed class ConclusaoDaAvaliacaoTests
{
    private readonly CadastroConcluidoDeTeste _cadastro = new();

    [Fact]
    public void Concluir_PrimeiroParecer_FicaVigenteEAssinadoPorQuemAvalia()
    {
        ParecerCifrado cifrado = Cifrado();

        ParecerDaBanca parecer = _cadastro.Avaliacao.Concluir(_cadastro.Avaliadora, Conferido, cifrado, ultimoParecer: null, Instante).Value!;

        _cadastro.Avaliacao.ParecerVigenteId.Should().Be(cifrado.Id);
        parecer.Should().BeEquivalentTo(new { cifrado.Id, AvaliacaoId = _cadastro.Avaliacao.Id, Numero = 1, RegistradoEm = Instante });
        parecer.Should().BeEquivalentTo(new { AtribuicaoId = _cadastro.Atribuicao.Id, DesignacaoId = _cadastro.Avaliadora.Id });
        parecer.Should().BeEquivalentTo(new { RegistradoPorEmissor = "emissor-de-teste", RegistradoPorContaId = "avaliadora" });
        parecer.ParecerSubstituidoId.Should().BeNull();
        parecer.Conteudo.Should().BeSameAs(cifrado.Conteudo);
    }

    [Fact]
    public void Concluir_ItensCifradosEmOutraOrdem_GuardaCadaConteudoNoDocumentoDele()
    {
        ParecerCifrado cifrado = Cifrado();
        ParecerCifrado foraDeOrdem = cifrado with { Itens = [.. cifrado.Itens.Reverse()] };

        ParecerDaBanca parecer = _cadastro.Avaliacao.Concluir(_cadastro.Avaliadora, Conferido, foraDeOrdem, null, Instante).Value!;

        parecer.Itens.Select(static item => (item.Id, item.ParecerId, item.ComprovanteId, item.ExigenciaId, item.Conteudo)).Should().Equal(
            cifrado.Itens.Zip(Conferido.Itens, (item, decisao) =>
                (item.Id, cifrado.Id, item.ComprovanteId, decisao.Item.ExigenciaId, item.Conteudo)));
    }

    [Fact]
    public void Concluir_ComListaDeConferencia_GuardaAsRespostasNumSoConteudo()
    {
        ParecerCifrado cifrado = Cifrado();

        ParecerDaBanca parecer = _cadastro.Avaliacao.Concluir(_cadastro.Avaliadora, Conferido, cifrado, null, Instante).Value!;

        parecer.Marcacoes.Should().BeSameAs(cifrado.Marcacoes);
    }

    [Fact]
    public void Concluir_CadastroJaConcluido_SubstituiOParecerVigente()
    {
        ParecerDaBanca primeiro = _cadastro.Concluir();

        ParecerDaBanca segundo = _cadastro.Concluir(primeiro);

        segundo.Should().BeEquivalentTo(new { Numero = 2, ParecerSubstituidoId = primeiro.Id });
        _cadastro.Avaliacao.ParecerVigenteId.Should().Be(segundo.Id);
    }

    [Fact]
    public void Concluir_DepoisDeDevolvido_SubstituiOUltimoParecer()
    {
        ParecerDaBanca primeiro = _cadastro.Concluir();
        _cadastro.Devolver();

        ParecerDaBanca segundo = _cadastro.Concluir(primeiro);

        segundo.Should().BeEquivalentTo(new { Numero = 2, ParecerSubstituidoId = primeiro.Id });
    }

    [Fact]
    public void Concluir_DevolvidoEPassadoAOutraPessoa_AssinaPelaNovaAtribuicao()
    {
        ParecerDaBanca primeiro = _cadastro.Concluir();
        _cadastro.Devolver();
        DesignacaoNaBanca outra = Designacao("outra-avaliadora");
        AtribuicaoDaAvaliacao nova = _cadastro.Avaliacao.Atribuir(outra, Presidencia, Justificativa, Instante).Value!;

        ParecerDaBanca segundo = _cadastro.Avaliacao.Concluir(outra, Conferido, Cifrado(), primeiro, Instante).Value!;

        segundo.Should().BeEquivalentTo(new { AtribuicaoId = nova.Id, DesignacaoId = outra.Id, RegistradoPorContaId = "outra-avaliadora", Numero = 2 });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Concluir_PorQuemNaoTemOCadastro_RecusaENaoAltera(bool cadastroLivre)
    {
        AvaliacaoDaConvocacao avaliacao = cadastroLivre ? AvaliacaoLivre() : _cadastro.Avaliacao;

        Result<ParecerDaBanca> recusa = avaliacao.Concluir(Designacao("outra-avaliadora"), Conferido, Cifrado(), null, Instante);

        recusa.Error.Should().Be(new DomainError(AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce,
            "O cadastro está com outra pessoa ou voltou para a lista da banca."));
        avaliacao.ParecerVigenteId.Should().BeNull();
    }

    [Fact]
    public void Concluir_SemInformarOParecerVigente_Falha()
    {
        _cadastro.Concluir();

        FluentActions.Invoking(() => _cadastro.Concluir(ultimoParecer: null)).Should().Throw<ArgumentException>().WithParameterName("ultimoParecer");
    }

    [Fact]
    public void Concluir_ComParecerDeOutraAvaliacao_Falha() =>
        FluentActions.Invoking(() => _cadastro.Concluir(new CadastroConcluidoDeTeste().Concluir()))
            .Should().Throw<ArgumentException>().WithParameterName("ultimoParecer");

    [Fact]
    public void Concluir_ConteudoCifradoSemUmDocumento_Falha()
    {
        ParecerCifrado completo = Cifrado();
        ParecerCifrado incompleto = completo with { Itens = [.. completo.Itens.Skip(1)] };

        FluentActions.Invoking(() => _cadastro.Avaliacao.Concluir(_cadastro.Avaliadora, Conferido, incompleto, null, Instante))
            .Should().Throw<ArgumentException>().WithParameterName("cifrado");
        _cadastro.Avaliacao.ParecerVigenteId.Should().BeNull();
    }

    [Fact]
    public void Concluir_InstanteEmOutroFuso_GuardaEmUtcComAPrecisaoDoBanco()
    {
        DateTimeOffset local = new DateTimeOffset(2027, 2, 2, 9, 0, 0, TimeSpan.FromHours(-3)).AddTicks(7);

        ParecerDaBanca parecer = _cadastro.Avaliacao.Concluir(_cadastro.Avaliadora, Conferido, Cifrado(), null, local).Value!;

        parecer.RegistradoEm.Should().BeExactly(Instante);
    }
}
