namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Events;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

public sealed class ConvocacaoTests
{
    private static readonly DateTimeOffset Instante = new(2026, 1, 15, 9, 30, 0, TimeSpan.Zero);

    private readonly Chamada _chamada = Chamada.Criar(Guid.NewGuid(), 1, Instante, Instante.AddDays(5));
    private readonly Guid _inscricaoId = Guid.NewGuid();
    private readonly Guid _candidatoId = Guid.NewGuid();
    private readonly FakeTimeProvider _relogio = new(Instante);

    private static GrupoDeVagasDeOrigem Grupo(CopiaDaOfertaDeCurso oferta) => new(oferta, new ModalidadeDaConvocacao("GERAL", "Ampla concorrência"));

    [Fact]
    public void Convocar_MesmaOfertaEmDuasConvocacoes_CadaUmaGuardaCopiaPropria()
    {
        CopiaDaOfertaDeCurso oferta = new CopiaDaOfertaDeCursoDeTeste().Construir();
        Convocacao primeira = _chamada.Convocar(_inscricaoId, _candidatoId,
            ProtocoloConvocacao.Gerar(1, 1, _relogio), 1, Grupo(oferta), _relogio);
        Convocacao segunda = _chamada.Convocar(Guid.NewGuid(), Guid.NewGuid(),
            ProtocoloConvocacao.Gerar(1, 2, _relogio), 2, Grupo(oferta), _relogio);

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

        Convocacao convocacao = _chamada.Convocar(_inscricaoId, _candidatoId, protocolo, 3, Grupo(new CopiaDaOfertaDeCursoDeTeste().Construir()), _relogio);

        convocacao.Status.Should().Be(StatusConvocacao.Pendente);
        convocacao.ChamadaId.Should().Be(_chamada.Id);
        convocacao.InscricaoId.Should().Be(_inscricaoId);
        convocacao.CandidatoId.Should().Be(_candidatoId);
        convocacao.Protocolo.Should().Be(protocolo);
        convocacao.Posicao.Should().Be(3);
        convocacao.GrupoDeVagasDeOrigem.Oferta.Should().Be(new CopiaDaOfertaDeCursoDeTeste().Construir());
        convocacao.DataManifestacao.Should().BeNull();
    }

    [Fact(DisplayName = "Convocação criada registra uma única vez o evento de candidato convocado, no instante do relógio")]
    public void Convocar_ComDadosValidos_RegistraUmUnicoEventoDeCandidatoConvocado()
    {
        ProtocoloConvocacao protocolo = ProtocoloConvocacao.Gerar(1, 1, _relogio);

        Convocacao convocacao = _chamada.Convocar(_inscricaoId, _candidatoId, protocolo, 3, Grupo(new CopiaDaOfertaDeCursoDeTeste().Construir()), _relogio);

        CandidatoConvocadoEvent evento = convocacao.DomainEvents.Should().ContainSingle().Which
            .Should().BeOfType<CandidatoConvocadoEvent>().Subject;
        evento.InscricaoId.Should().Be(_inscricaoId);
        evento.CandidatoId.Should().Be(_candidatoId);
        evento.ChamadaId.Should().Be(_chamada.Id);
        evento.Protocolo.Should().Be(protocolo.Valor);
        evento.OccurredOn.Should().Be(Instante);
    }

    [Fact(DisplayName = "Com protocolo e relógio nulos, a criação falha pelo protocolo")]
    public void Convocar_ProtocoloNuloERelogioNulo_FalhaPeloProtocolo()
    {
        Action criar = () => _chamada.Convocar(_inscricaoId, _candidatoId, null!, 3, Grupo(new CopiaDaOfertaDeCursoDeTeste().Construir()), null!);

        criar.Should().Throw<ArgumentNullException>().WithParameterName("protocolo");
    }
    [Fact]
    public void Convocar_GrupoDeOrigemNulo_LancaArgumentNullException()
    {
        ProtocoloConvocacao protocolo = ProtocoloConvocacao.Gerar(1, 1, _relogio);
        Action criar = () => _chamada.Convocar(_inscricaoId, _candidatoId, protocolo, 3, null!, _relogio);
        criar.Should().Throw<ArgumentNullException>().WithParameterName("grupoDeVagasDeOrigem");
    }
}
