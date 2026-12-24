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

        ParecerDaBanca parecer = _cadastro.ConcluirCom(cifrado).Value!;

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

        ParecerDaBanca parecer = _cadastro.ConcluirCom(foraDeOrdem).Value!;

        parecer.Itens.Select(static item => (item.Id, item.ParecerId, item.ComprovanteId, item.ExigenciaId, item.Conteudo)).Should().Equal(
            cifrado.Itens.Zip(Conferido.Itens, (item, decisao) =>
                (item.Id, cifrado.Id, item.ComprovanteId, decisao.Item.ExigenciaId, item.Conteudo)));
    }

    [Fact]
    public void Concluir_ComListaDeConferencia_GuardaAsRespostasNumSoConteudo()
    {
        ParecerCifrado cifrado = Cifrado();

        ParecerDaBanca parecer = _cadastro.ConcluirCom(cifrado).Value!;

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
        ParecerCifrado cifrado = Cifrado();

        ParecerDaBanca segundo = _cadastro.Avaliacao.Concluir(outra, Conferido, cifrado, Lidos(cifrado), primeiro, Instante).Value!;

        segundo.Should().BeEquivalentTo(new { AtribuicaoId = nova.Id, DesignacaoId = outra.Id, RegistradoPorContaId = "outra-avaliadora", Numero = 2 });
    }

    [Fact]
    public void LeuOsComprovantes_SoComExatamenteOsMesmosEmQualquerOrdem()
    {
        ParecerDaBanca parecer = _cadastro.Concluir();
        Guid[] lidos = [.. parecer.ComprovantesConferidos];

        parecer.LeuOsComprovantes([.. lidos.Reverse(), lidos[0]]).Should().BeTrue();
        parecer.LeuOsComprovantes([.. lidos, Guid.CreateVersion7()]).Should().BeFalse();
        parecer.LeuOsComprovantes(lidos[1..]).Should().BeFalse();
        parecer.LeuOsComprovantes([.. lidos[1..], Guid.CreateVersion7()]).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Concluir_PorQuemNaoTemOCadastro_RecusaENaoAltera(bool cadastroLivre)
    {
        AvaliacaoDaConvocacao avaliacao = cadastroLivre ? AvaliacaoLivre() : _cadastro.Avaliacao;
        ParecerCifrado cifrado = Cifrado();

        Result<ParecerDaBanca> recusa = avaliacao.Concluir(
            Designacao("outra-avaliadora"), Conferido, cifrado, Lidos(cifrado), null, Instante);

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

        FluentActions.Invoking(() => _cadastro.ConcluirCom(incompleto))
            .Should().Throw<ArgumentException>().WithParameterName("cifrado");
        _cadastro.Avaliacao.ParecerVigenteId.Should().BeNull();
    }

    [Fact]
    public void Concluir_ComOutrosEnviosLidos_GuardaCadaComprovanteUmaVezAindaQueSemDocumento()
    {
        ParecerCifrado cifrado = Cifrado();
        Guid semDocumento = Guid.CreateVersion7();
        Guid[] lidos = [semDocumento, .. Lidos(cifrado), semDocumento];

        ParecerDaBanca parecer = _cadastro.Avaliacao.Concluir(
            _cadastro.Avaliadora, Conferido, cifrado, lidos, null, Instante).Value!;

        parecer.ComprovantesConferidos.Should().Equal(lidos.Distinct().Order());
    }

    [Theory]
    [InlineData(ComprovantesInvalidos.Nenhum)]
    [InlineData(ComprovantesInvalidos.SemODeUmDocumento)]
    [InlineData(ComprovantesInvalidos.ComIdentificadorVazio)]
    public void Concluir_ComprovantesInvalidos_FalhaENaoAltera(ComprovantesInvalidos quais)
    {
        ParecerCifrado cifrado = Cifrado();
        Guid[] lidos = quais switch
        {
            ComprovantesInvalidos.Nenhum => [],
            ComprovantesInvalidos.SemODeUmDocumento => [.. Lidos(cifrado).Skip(1)],
            _ => [.. Lidos(cifrado), Guid.Empty],
        };

        FluentActions.Invoking(() => _cadastro.Avaliacao.Concluir(_cadastro.Avaliadora, Conferido, cifrado, lidos, null, Instante))
            .Should().Throw<ArgumentException>().WithParameterName("comprovantes");
        _cadastro.Avaliacao.ParecerVigenteId.Should().BeNull();
    }

    public enum ComprovantesInvalidos
    {
        Nenhum,
        SemODeUmDocumento,
        ComIdentificadorVazio,
    }

    [Fact]
    public void Concluir_InstanteEmOutroFuso_GuardaEmUtcComAPrecisaoDoBanco()
    {
        DateTimeOffset local = new DateTimeOffset(2027, 2, 2, 9, 0, 0, TimeSpan.FromHours(-3)).AddTicks(7);
        ParecerCifrado cifrado = Cifrado();

        ParecerDaBanca parecer = _cadastro.Avaliacao.Concluir(
            _cadastro.Avaliadora, Conferido, cifrado, Lidos(cifrado), null, local).Value!;

        parecer.RegistradoEm.Should().BeExactly(Instante);
    }
}
