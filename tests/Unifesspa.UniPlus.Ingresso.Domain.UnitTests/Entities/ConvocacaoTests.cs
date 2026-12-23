namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

public sealed class ConvocacaoTests
{
    private readonly Chamada _chamada = new ChamadaDeTeste().Construir();
    private readonly Guid _inscricaoId = Guid.NewGuid();

    [Fact]
    public void Convocar_MesmaOfertaEmDuasConvocacoes_CadaUmaGuardaCopiaPropria()
    {
        CopiaDaOfertaDeCurso oferta = new CopiaDaOfertaDeCursoDeTeste().Construir();
        GrupoDeVagasDeOrigem grupo = new GrupoDeVagasDeOrigemDeTeste { Oferta = oferta }.Construir();

        Convocacao primeira = _chamada.Convocar(_inscricaoId, 1, grupo, TipoDaConvocacao.Vaga);
        Convocacao segunda = _chamada.Convocar(Guid.NewGuid(), 2, grupo, TipoDaConvocacao.Vaga);

        primeira.GrupoDeVagasDeOrigem.Oferta.Should().NotBeSameAs(oferta).And.NotBeSameAs(segunda.GrupoDeVagasDeOrigem.Oferta);
        segunda.GrupoDeVagasDeOrigem.Oferta.Should().NotBeSameAs(oferta);
        primeira.GrupoDeVagasDeOrigem.Oferta.Should().Be(oferta);
        segunda.GrupoDeVagasDeOrigem.Oferta.Should().Be(oferta);
        primeira.GrupoDeVagasDeOrigem.Oferta.Turnos.Should().Equal(oferta.Turnos);
    }

    [Fact(DisplayName = "Convocação criada nasce pendente com os dados informados")]
    public void Convocar_ComDadosValidos_NasceComStatusPendenteEOsDadosInformados()
    {
        GrupoDeVagasDeOrigem grupo = new GrupoDeVagasDeOrigemDeTeste().Construir();

        Convocacao convocacao = _chamada.Convocar(_inscricaoId, 3, grupo, TipoDaConvocacao.Vaga);

        convocacao.Status.Should().Be(StatusConvocacao.Pendente);
        convocacao.ChamadaId.Should().Be(_chamada.Id);
        convocacao.InscricaoId.Should().Be(_inscricaoId);
        convocacao.Protocolo.Should().Be(ProtocoloConvocacao.Gerar(_chamada.Id, _chamada.Numero, 1, _chamada.DataPublicacao));
        convocacao.Posicao.Should().Be(3);
        convocacao.GrupoDeVagasDeOrigem.Should().Be(grupo);
        convocacao.DataManifestacao.Should().BeNull();
    }

    [Theory(DisplayName = "A convocação guarda se ocupa uma vaga ou o cadastro de reserva")]
    [InlineData(TipoDaConvocacao.Vaga)]
    [InlineData(TipoDaConvocacao.CadastroDeReserva)]
    public void Convocar_TipoInformado_Guarda(TipoDaConvocacao tipo)
    {
        Convocacao convocacao = _chamada.Convocar(_inscricaoId, 1, new GrupoDeVagasDeOrigemDeTeste().Construir(), tipo);

        convocacao.Tipo.Should().Be(tipo);
    }

    [Fact]
    public void GrupoDeVagasDeOrigem_SemOIdentificadorDaOferta_LancaArgumentOutOfRangeException()
    {
        Action criar = () => new GrupoDeVagasDeOrigemDeTeste { OfertaCursoOrigemId = Guid.Empty }.Construir();

        criar.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("ofertaCursoOrigemId");
    }

    [Fact(DisplayName = "Duas chamadas de número 1 publicadas no mesmo dia não repetem o protocolo")]
    public void Convocar_DuasChamadasDeMesmoNumeroNoMesmoDia_ProtocolosDiferentes()
    {
        Chamada outra = new ChamadaDeTeste().Construir();
        GrupoDeVagasDeOrigem grupo = new GrupoDeVagasDeOrigemDeTeste().Construir();

        Convocacao daPrimeira = _chamada.Convocar(_inscricaoId, 1, grupo, TipoDaConvocacao.Vaga);
        Convocacao daOutra = outra.Convocar(_inscricaoId, 1, grupo, TipoDaConvocacao.Vaga);

        outra.Numero.Should().Be(_chamada.Numero);
        outra.DataPublicacao.Should().Be(_chamada.DataPublicacao);
        daOutra.Protocolo.Should().NotBe(daPrimeira.Protocolo);
    }

    [Fact(DisplayName = "O protocolo cabe na coluna mesmo com os maiores números")]
    public void Gerar_ComOsMaioresNumeros_CabeEmCinquentaCaracteres()
    {
        ProtocoloConvocacao protocolo = ProtocoloConvocacao.Gerar(Guid.NewGuid(), int.MaxValue, int.MaxValue, ChamadaDeTeste.Publicacao);

        protocolo.Valor.Length.Should().BeLessThanOrEqualTo(50);
    }

    [Fact]
    public void Convocar_GrupoDeOrigemNulo_LancaArgumentNullException()
    {
        Action criar = () => _chamada.Convocar(_inscricaoId, 3, null!, TipoDaConvocacao.Vaga);

        criar.Should().Throw<ArgumentNullException>().WithParameterName("grupoDeVagasDeOrigem");
    }
}
