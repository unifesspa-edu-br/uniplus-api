namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDasDesignacoesDasBancasRetiradasTests
{
    [Theory]
    [InlineData(true, false, "designação registrada")]
    [InlineData(false, true, "designação em montagem")]
    public void Conferir_BancaComDesignacao_RecusaComTipoDeDesignacao(bool registrada, bool montagem, string tipo)
    {
        BancaRetirada banca = Retirada("avaliacao");
        FieldError recusa = ConferenciaDasDesignacoesDasBancasRetiradas.Conferir([banca], Dados(banca.Id, registrada, montagem))
            .Should().ContainSingle().Subject;
        recusa.Field.Should().Be("/cronograma/fases/0/bancasRequeridas");
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.BancaComDesignacaoNaoSai);
        recusa.Error.Message.Should().Contain("avaliacao").And.Contain(tipo);
        recusa.Error.Message.Should().NotContain("pessoa").And.NotContain("conta");
    }

    [Fact]
    public void Conferir_DesignacaoRevogadaIsolada_NaoRecusa() =>
        ConferenciaDasDesignacoesDasBancasRetiradas.Conferir([Retirada("avaliacao")], Dados(Guid.NewGuid(), false, false)).Should().BeEmpty();

    [Fact]
    public void Conferir_DuasDesignacoesEmDuasBancas_RecusaUmaVezPorBanca()
    {
        BancaRetirada primeira = Retirada("primeira");
        BancaRetirada segunda = Retirada("segunda");
        DadosDaExecucao dados = Dados(primeira.Id, true, true) with
        {
            BancasComDesignacaoRegistrada = new HashSet<Guid> { primeira.Id, segunda.Id },
            BancasComDesignacaoEmMontagem = new HashSet<Guid> { primeira.Id, segunda.Id },
        };
        IReadOnlyList<FieldError> recusas = ConferenciaDasDesignacoesDasBancasRetiradas.Conferir([primeira, segunda], dados);
        recusas.Should().HaveCount(2);
        recusas[0].Error.Message.Should().Contain("primeira").And.Contain("designação registrada").And.Contain("designação em montagem");
        recusas[1].Error.Message.Should().Contain("segunda").And.Contain("designação registrada").And.Contain("designação em montagem");
        recusas.Should().OnlyContain(recusa => recusa.Field == primeira.Ponteiro);
    }

    [Fact]
    public void Conferir_SemRetirada_NaoRecusa() =>
        ConferenciaDasDesignacoesDasBancasRetiradas.Conferir([], Dados(Guid.NewGuid(), true, true)).Should().BeEmpty();

    private static BancaRetirada Retirada(string chave) =>
        new(LugarDaBanca.Fase, "prova", ChaveLocal.Criar(chave).Value, Guid.NewGuid(), "/cronograma/fases/0/bancasRequeridas");

    private static DadosDaExecucao Dados(Guid banca, bool registrada, bool montagem) => new()
    {
        Instante = FaseDaRetificacaoDeTeste.Instante,
        FasesIniciadas = FasesIniciadas.Nenhuma,
        ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>(),
        BancasComDesignacaoRegistrada = registrada ? new HashSet<Guid> { banca } : new HashSet<Guid>(),
        BancasComDesignacaoEmMontagem = montagem ? new HashSet<Guid> { banca } : new HashSet<Guid>(),
    };
}
