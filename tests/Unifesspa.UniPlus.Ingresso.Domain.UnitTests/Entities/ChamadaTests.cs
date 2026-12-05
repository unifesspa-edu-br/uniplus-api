namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;

public sealed class ChamadaTests
{
    private static readonly DateTimeOffset Instante = new(2026, 1, 15, 9, 30, 0, TimeSpan.Zero);
    private readonly TimeProvider _relogio = new FakeTimeProvider(Instante);

    [Fact]
    public void Convocar_GrupoInformado_GuardaOfertaEModalidade()
    {
        Chamada chamada = NovaChamada();
        GrupoDeVagasDeOrigem grupo = NovoGrupo("GERAL");
        Convocacao convocacao = Convocar(chamada, Guid.NewGuid(), grupo);
        convocacao.GrupoDeVagasDeOrigem.Should().Be(grupo);
        convocacao.GrupoDeVagasDeOrigem.Oferta.Should().NotBeSameAs(grupo.Oferta);
        chamada.Convocacoes.Should().ContainSingle().Which.Should().BeSameAs(convocacao);
    }

    [Fact]
    public void Convocar_InscricaoRepetidaNaMesmaModalidade_NaoAcrescentaConvocacaoNemEvento()
    {
        Chamada chamada = NovaChamada();
        Guid inscricao = Guid.NewGuid();
        GrupoDeVagasDeOrigem grupo = NovoGrupo("GERAL");
        Convocacao primeira = Convocar(chamada, inscricao, grupo);
        int eventos = primeira.DomainEvents.Count;
        Action convocar = () => Convocar(chamada, inscricao, grupo);
        convocar.Should().Throw<InvalidOperationException>();
        chamada.Convocacoes.Should().ContainSingle().Which.Should().BeSameAs(primeira);
        primeira.DomainEvents.Should().HaveCount(eventos);
        chamada.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Convocar_InscricaoRepetidaNaChamada_LancaExcecao()
    {
        Chamada chamada = NovaChamada();
        Guid inscricao = Guid.NewGuid();
        Convocar(chamada, inscricao, NovoGrupo("GERAL"));
        Action convocar = () => Convocar(chamada, inscricao, NovoGrupo("RESERVA"));
        convocar.Should().Throw<InvalidOperationException>().WithMessage("A inscrição já foi convocada nesta chamada.");
        chamada.Convocacoes.Should().ContainSingle();
    }

    [Theory]
    [InlineData("GERAL")]
    [InlineData("RESERVA")]
    public void Convocar_MesmaInscricaoEmOutraChamada_AceitaModalidade(string codigo)
    {
        Guid inscricao = Guid.NewGuid();
        Convocacao primeira = Convocar(NovaChamada(), inscricao, NovoGrupo("GERAL"));
        Convocacao segunda = Convocar(NovaChamada(), inscricao, NovoGrupo(codigo));
        primeira.GrupoDeVagasDeOrigem.Modalidade.Codigo.Should().Be("GERAL");
        segunda.GrupoDeVagasDeOrigem.Modalidade.Codigo.Should().Be(codigo);
    }

    [Fact]
    public void Convocar_ConvocacaoAnteriorExcluida_AceitaInscricao()
    {
        Chamada chamada = NovaChamada();
        Guid inscricao = Guid.NewGuid();
        Convocar(chamada, inscricao, NovoGrupo("GERAL")).MarkAsDeleted("sistema", Instante);
        Convocacao nova = Convocar(chamada, inscricao, NovoGrupo("GERAL"));
        nova.InscricaoId.Should().Be(inscricao);
    }

    private Convocacao Convocar(Chamada chamada, Guid inscricao, GrupoDeVagasDeOrigem grupo) =>
        chamada.Convocar(inscricao, Guid.NewGuid(), ProtocoloConvocacao.Gerar(1, 1, _relogio), 1, grupo, _relogio);

    private static Chamada NovaChamada() => Chamada.Criar(Guid.NewGuid(), 1, Instante, Instante.AddDays(5));

    private static GrupoDeVagasDeOrigem NovoGrupo(string codigo) =>
        new(new CopiaDaOfertaDeCursoDeTeste().Construir(), new ModalidadeDaConvocacao(codigo, "Modalidade de concorrência"));
}
