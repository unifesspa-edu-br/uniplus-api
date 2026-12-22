namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

public sealed class ConvocacaoTests
{
    private readonly Chamada _chamada = new ChamadaDeTeste().Construir();
    private readonly Guid _inscricaoId = Guid.NewGuid();
    private readonly FakeTimeProvider _relogio = new(ChamadaDeTeste.Publicacao);

    [Fact]
    public void Convocar_MesmaOfertaEmDuasConvocacoes_CadaUmaGuardaCopiaPropria()
    {
        CopiaDaOfertaDeCurso oferta = new CopiaDaOfertaDeCursoDeTeste().Construir();
        GrupoDeVagasDeOrigem grupo = new GrupoDeVagasDeOrigemDeTeste { Oferta = oferta }.Construir();

        Convocacao primeira = _chamada.Convocar(_inscricaoId, ProtocoloConvocacao.Gerar(1, 1, _relogio), 1, grupo).Value!;
        Convocacao segunda = _chamada.Convocar(Guid.NewGuid(), ProtocoloConvocacao.Gerar(1, 2, _relogio), 2, grupo).Value!;

        primeira.GrupoDeVagasDeOrigem.Oferta.Should().NotBeSameAs(oferta).And.NotBeSameAs(segunda.GrupoDeVagasDeOrigem.Oferta);
        segunda.GrupoDeVagasDeOrigem.Oferta.Should().NotBeSameAs(oferta);
        primeira.GrupoDeVagasDeOrigem.Oferta.Should().Be(oferta);
        segunda.GrupoDeVagasDeOrigem.Oferta.Should().Be(oferta);
        primeira.GrupoDeVagasDeOrigem.Oferta.Turnos.Should().Equal(oferta.Turnos);
    }

    [Fact(DisplayName = "Convocação criada nasce pendente com os dados informados")]
    public void Convocar_ComDadosValidos_NasceComStatusPendenteEOsDadosInformados()
    {
        ProtocoloConvocacao protocolo = ProtocoloConvocacao.Gerar(1, 1, _relogio);
        GrupoDeVagasDeOrigem grupo = new GrupoDeVagasDeOrigemDeTeste().Construir();

        Convocacao convocacao = _chamada.Convocar(_inscricaoId, protocolo, 3, grupo).Value!;

        convocacao.Status.Should().Be(StatusConvocacao.Pendente);
        convocacao.ChamadaId.Should().Be(_chamada.Id);
        convocacao.InscricaoId.Should().Be(_inscricaoId);
        convocacao.Protocolo.Should().Be(protocolo);
        convocacao.Posicao.Should().Be(3);
        convocacao.GrupoDeVagasDeOrigem.Should().Be(grupo);
        convocacao.DataManifestacao.Should().BeNull();
    }

    [Fact]
    public void GrupoDeVagasDeOrigem_SemOIdentificadorDaOferta_LancaArgumentOutOfRangeException()
    {
        Action criar = () => new GrupoDeVagasDeOrigemDeTeste { OfertaCursoOrigemId = Guid.Empty }.Construir();

        criar.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("ofertaCursoOrigemId");
    }

    [Fact]
    public void Convocar_ProtocoloNulo_LancaArgumentNullException()
    {
        Action criar = () => _chamada.Convocar(_inscricaoId, null!, 3, new GrupoDeVagasDeOrigemDeTeste().Construir());

        criar.Should().Throw<ArgumentNullException>().WithParameterName("protocolo");
    }

    [Fact]
    public void Convocar_GrupoDeOrigemNulo_LancaArgumentNullException()
    {
        Action criar = () => _chamada.Convocar(_inscricaoId, ProtocoloConvocacao.Gerar(1, 1, _relogio), 3, null!);

        criar.Should().Throw<ArgumentNullException>().WithParameterName("grupoDeVagasDeOrigem");
    }
}
