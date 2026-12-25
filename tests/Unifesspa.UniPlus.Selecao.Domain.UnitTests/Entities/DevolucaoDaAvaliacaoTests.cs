namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using static CadastroConcluidoDeTeste;

public sealed class DevolucaoDaAvaliacaoTests
{
    private readonly CadastroConcluidoDeTeste _cadastro = new();

    [Fact]
    public void Devolver_CadastroConcluido_RegistraQuemDevolveuOParecerEAJustificativa()
    {
        ParecerDaBanca parecer = _cadastro.Concluir();
        Guid id = Guid.CreateVersion7();

        DevolucaoDaAvaliacao devolucao = _cadastro.Avaliacao.Devolver(id, Presidencia, Justificativa, Instante).Value!;

        devolucao.Should().BeEquivalentTo(new { Id = id, AvaliacaoId = _cadastro.Avaliacao.Id, ParecerId = parecer.Id, DevolvidaEm = Instante });
        devolucao.Should().BeEquivalentTo(new { DevolvidaPorEmissor = "emissor-da-presidencia", DevolvidaPorContaId = "presidencia" });
        devolucao.Justificativa.Should().BeSameAs(Justificativa);
    }

    [Fact]
    public void Devolver_CadastroConcluido_VoltaAAnaliseComAMesmaPessoa()
    {
        _cadastro.Concluir();

        _cadastro.Devolver();

        _cadastro.Avaliacao.ParecerVigenteId.Should().BeNull();
        _cadastro.Avaliacao.Should().BeEquivalentTo(new { DesignacaoId = _cadastro.Avaliadora.Id, AtribuicaoVigenteId = _cadastro.Atribuicao.Id });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Devolver_CadastroSemParecerVigente_Recusa(bool jaDevolvido)
    {
        if (jaDevolvido)
        {
            _cadastro.Concluir();
            _cadastro.Devolver();
        }

        Result<DevolucaoDaAvaliacao> recusa = _cadastro.Avaliacao.Devolver(Guid.CreateVersion7(), Presidencia, Justificativa, Instante);

        recusa.Error.Should().Be(new DomainError(AvaliacaoDaConvocacaoErrorCodes.NaoConcluida,
            "Só é possível devolver um cadastro com parecer registrado ou, na banca que decide por votação, com a votação encerrada."));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Atribuir_CadastroConcluido_RecusaAteSerDevolvido(bool aMesmaPessoa)
    {
        _cadastro.Concluir();
        DesignacaoNaBanca destino = aMesmaPessoa ? _cadastro.Avaliadora : Designacao("outra-avaliadora");

        Result<AtribuicaoDaAvaliacao> recusa = _cadastro.Avaliacao.Atribuir(destino, Presidencia, Justificativa, Instante);

        recusa.Error.Should().Be(new DomainError(AvaliacaoDaConvocacaoErrorCodes.JaConcluida,
            "Devolva o cadastro para nova análise antes de atribuí-lo."));
        _cadastro.Avaliacao.AtribuicaoVigenteId.Should().Be(_cadastro.Atribuicao.Id);
    }

    [Fact]
    public void Atribuir_CadastroDevolvido_PassaAOutraPessoa()
    {
        _cadastro.Concluir();
        _cadastro.Devolver();
        DesignacaoNaBanca destino = Designacao("outra-avaliadora");

        _cadastro.Avaliacao.Atribuir(destino, Presidencia, Justificativa, Instante).IsSuccess.Should().BeTrue();

        _cadastro.Avaliacao.DesignacaoId.Should().Be(destino.Id);
    }
}
