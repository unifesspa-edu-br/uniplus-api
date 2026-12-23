namespace Unifesspa.UniPlus.Ingresso.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ChamadaTests
{
    private static readonly DateTimeOffset Publicacao = ChamadaDeTeste.Publicacao;

    [Fact]
    public void Criar_DadosValidos_GuardaProcessoFaseVersaoEPeriodo()
    {
        Guid processo = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        PeriodoDeEnvio periodo = PeriodoValido();

        Chamada chamada = Chamada.Criar(processo, Fase(), versao, 2, periodo.Inicio, periodo.Fim, Publicacao).Value!;

        chamada.ProcessoSeletivoId.Should().Be(processo);
        chamada.FaseChave.Should().Be(Fase());
        chamada.VersaoConfiguracaoId.Should().Be(versao);
        chamada.Numero.Should().Be(2);
        chamada.PeriodoDeEnvio.Should().Be(periodo);
        chamada.DataPublicacao.Should().Be(Publicacao);
        chamada.Status.Should().Be(StatusChamada.Agendada);
    }

    [Fact(DisplayName = "Duas chamadas com o mesmo período não dividem a mesma instância")]
    public void Criar_MesmoPeriodoEmDuasChamadas_CadaUmaGuardaCopiaPropria()
    {
        Chamada primeira = Criar(Guid.NewGuid(), Fase(), Guid.NewGuid()).Value!;
        Chamada segunda = Criar(Guid.NewGuid(), Fase(), Guid.NewGuid()).Value!;

        primeira.PeriodoDeEnvio.Should().Be(segunda.PeriodoDeEnvio).And.NotBeSameAs(segunda.PeriodoDeEnvio);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PeriodoDeEnvio_FimNaoPosteriorAoInicio_Recusa(int horasDepoisDoInicio)
    {
        Result<PeriodoDeEnvio> periodo = PeriodoDeEnvio.Criar(Publicacao, Publicacao.AddHours(horasDepoisDoInicio));

        periodo.Error!.Code.Should().Be(ChamadaErrorCodes.PeriodoInvalido);
    }

    [Fact]
    public void PeriodoDeEnvio_DiferencaMenorQueUmMicrossegundo_Recusa()
    {
        Result<PeriodoDeEnvio> periodo = PeriodoDeEnvio.Criar(Publicacao, Publicacao.AddTicks(5));

        periodo.Error!.Code.Should().Be(ChamadaErrorCodes.PeriodoInvalido);
    }

    [Fact]
    public void PeriodoDeEnvio_InstantesEmOutroFuso_GuardaEmUtc()
    {
        DateTimeOffset inicio = new(2026, 2, 1, 8, 0, 0, TimeSpan.FromHours(-3));

        PeriodoDeEnvio periodo = PeriodoDeEnvio.Criar(inicio, inicio.AddDays(1)).Value!;

        periodo.Inicio.Offset.Should().Be(TimeSpan.Zero);
        periodo.Inicio.Should().Be(inicio);
        periodo.Fim.Offset.Should().Be(TimeSpan.Zero);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Criar_FimDoEnvioNaoPosteriorAPublicacao_Recusa(int diasAposOFim)
    {
        Result<Chamada> chamada = Chamada.Criar(
            Guid.NewGuid(), Fase(), Guid.NewGuid(), 1, Publicacao.AddDays(-2), Publicacao, Publicacao.AddDays(diasAposOFim));

        chamada.Error!.Code.Should().Be(ChamadaErrorCodes.PeriodoInvalido);
    }

    [Theory]
    [InlineData(true, false, "processoSeletivoId")]
    [InlineData(false, true, "versaoConfiguracaoId")]
    public void Criar_IdentificadorVazio_LancaArgumentOutOfRangeException(bool semProcesso, bool semVersao, string parametro)
    {
        Guid processo = semProcesso ? Guid.Empty : Guid.NewGuid();
        Guid versao = semVersao ? Guid.Empty : Guid.NewGuid();

        Action criar = () => Criar(processo, Fase(), versao);

        criar.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(parametro);
    }

    [Fact]
    public void Criar_SemAChaveDaFase_LancaArgumentException()
    {
        Action criar = () => Criar(Guid.NewGuid(), default, Guid.NewGuid());

        criar.Should().Throw<ArgumentException>().WithParameterName("faseChave");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Criar_NumeroMenorQueUmEPeriodoInvertido_SomaAsDuasRecusas(int numero)
    {
        Result<Chamada> chamada = Chamada.Criar(
            Guid.NewGuid(), Fase(), Guid.NewGuid(), numero, Publicacao.AddDays(5), Publicacao.AddDays(1), Publicacao);

        chamada.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("numero", ChamadaErrorCodes.NumeroInvalido),
            ("fimDoEnvio", ChamadaErrorCodes.PeriodoInvalido));
    }

    [Fact]
    public void Convocar_GrupoInformado_GuardaOfertaEModalidade()
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        GrupoDeVagasDeOrigem grupo = new GrupoDeVagasDeOrigemDeTeste().Construir();

        Convocacao convocacao = Convocar(chamada, Guid.NewGuid(), grupo);

        convocacao.GrupoDeVagasDeOrigem.Should().Be(grupo);
        convocacao.GrupoDeVagasDeOrigem.OfertaCursoOrigemId.Should().Be(grupo.OfertaCursoOrigemId);
        convocacao.GrupoDeVagasDeOrigem.Oferta.Should().NotBeSameAs(grupo.Oferta);
        chamada.Convocacoes.Should().ContainSingle().Which.Should().BeSameAs(convocacao);
    }

    [Fact(DisplayName = "A chamada guarda o ato do resultado de onde a lista saiu")]
    public void RegistrarAtoDaClassificacao_AtoInformado_Guarda()
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        Guid ato = Guid.NewGuid();

        chamada.AtoDaClassificacaoId.Should().BeNull();
        chamada.RegistrarAtoDaClassificacao(ato);

        chamada.AtoDaClassificacaoId.Should().Be(ato);
    }

    [Fact]
    public void RegistrarAtoDaClassificacao_SemIdentificador_LancaArgumentOutOfRangeException()
    {
        Action registrar = () => new ChamadaDeTeste().Construir().RegistrarAtoDaClassificacao(Guid.Empty);

        registrar.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("atoDaClassificacaoId");
    }

    [Theory]
    [InlineData("GERAL")]
    [InlineData("RESERVA")]
    public void Convocar_InscricaoRepetidaNaChamada_LancaSemAcrescentar(string codigo)
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        Guid inscricao = Guid.NewGuid();
        Convocacao primeira = Convocar(chamada, inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir());

        Action repetir = () => Convocar(chamada, inscricao, new GrupoDeVagasDeOrigemDeTeste { ModalidadeCodigo = codigo }.Construir());

        repetir.Should().Throw<InvalidOperationException>();
        chamada.Convocacoes.Should().ContainSingle().Which.Should().BeSameAs(primeira);
    }

    [Theory]
    [InlineData("GERAL")]
    [InlineData("RESERVA")]
    public void Convocar_MesmaInscricaoEmOutraChamada_AceitaModalidade(string codigo)
    {
        Guid inscricao = Guid.NewGuid();

        Convocacao primeira = Convocar(new ChamadaDeTeste().Construir(), inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir());
        Convocacao segunda = Convocar(new ChamadaDeTeste().Construir(), inscricao,
            new GrupoDeVagasDeOrigemDeTeste { ModalidadeCodigo = codigo }.Construir());

        primeira.GrupoDeVagasDeOrigem.Modalidade.Codigo.Should().Be("GERAL");
        segunda.GrupoDeVagasDeOrigem.Modalidade.Codigo.Should().Be(codigo);
    }

    [Fact]
    public void Convocar_ConvocacaoAnteriorExcluida_AceitaInscricao()
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        Guid inscricao = Guid.NewGuid();
        Convocar(chamada, inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir()).MarkAsDeleted("sistema", Publicacao);

        Convocacao nova = Convocar(chamada, inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir());

        nova.InscricaoId.Should().Be(inscricao);
    }

    [Fact(DisplayName = "Prorrogar adia o fim e registra o fim anterior, o novo, o motivo e quem adiou")]
    public void Prorrogar_FimPosterior_AdiaERegistra()
    {
        Chamada chamada = Criar(Guid.NewGuid(), Fase(), Guid.NewGuid()).Value!;

        ProrrogacaoDaChamada registro = Prorrogar(chamada, Publicacao.AddDays(7), "  Sistema fora do ar  ", Publicacao).Value!;

        chamada.PeriodoDeEnvio.Inicio.Should().Be(Publicacao.AddDays(1));
        chamada.PeriodoDeEnvio.Fim.Should().Be(Publicacao.AddDays(7));
        registro.ChamadaId.Should().Be(chamada.Id);
        registro.FimAnterior.Should().Be(Publicacao.AddDays(5));
        registro.FimNovo.Should().Be(Publicacao.AddDays(7));
        registro.Motivo.Should().Be("Sistema fora do ar");
        registro.ProrrogadoPor.Should().Be("conta");
        registro.ProrrogadoPorNome.Should().Be("Nome de Quem Adia");
        registro.ProrrogadoEm.Should().Be(Publicacao);
    }

    [Theory(DisplayName = "Prorrogar recusa o envio terminado, o fim não posterior e o motivo que não vale")]
    [InlineData(5, 7, "motivo", ChamadaErrorCodes.EnvioEncerrado, null)]
    [InlineData(0, 5, "motivo", ChamadaErrorCodes.NovoFimInvalido, "fimDoEnvio")]
    [InlineData(0, 4, "motivo", ChamadaErrorCodes.NovoFimInvalido, "fimDoEnvio")]
    [InlineData(0, 7, "   ", ChamadaErrorCodes.MotivoDaProrrogacaoInvalido, "motivo")]
    public void Prorrogar_Recusado_NaoMudaOPeriodo(
        int diasDepoisDaPublicacao, int diasDoNovoFim, string motivo, string codigo, string? campo)
    {
        Chamada chamada = Criar(Guid.NewGuid(), Fase(), Guid.NewGuid()).Value!;

        Result<ProrrogacaoDaChamada> resultado = Prorrogar(
            chamada, Publicacao.AddDays(diasDoNovoFim), motivo, Publicacao.AddDays(diasDepoisDaPublicacao));

        resultado.Errors.Should().ContainSingle(recusa => recusa.Error.Code == codigo && recusa.Field == campo);
        chamada.PeriodoDeEnvio.Fim.Should().Be(Publicacao.AddDays(5));
    }

    [Fact(DisplayName = "Prorrogar soma as recusas do mesmo pedido")]
    public void Prorrogar_TudoErrado_SomaAsRecusas()
    {
        Chamada chamada = Criar(Guid.NewGuid(), Fase(), Guid.NewGuid()).Value!;

        Result<ProrrogacaoDaChamada> resultado = Prorrogar(
            chamada, Publicacao, new string('a', MotivoInformado.MaximoDeCaracteres + 1), Publicacao.AddDays(6));

        resultado.Errors.Select(recusa => recusa.Error.Code).Should().Equal(
            ChamadaErrorCodes.EnvioEncerrado,
            ChamadaErrorCodes.NovoFimInvalido,
            ChamadaErrorCodes.MotivoDaProrrogacaoInvalido);
    }

    private static Result<ProrrogacaoDaChamada> Prorrogar(
        Chamada chamada, DateTimeOffset novoFim, string motivo, DateTimeOffset agora) =>
        chamada.Prorrogar(novoFim, motivo, "conta", "Nome de Quem Adia", agora);

    private static PeriodoDeEnvio PeriodoValido() => PeriodoDeEnvio.Criar(Publicacao.AddDays(1), Publicacao.AddDays(5)).Value!;

    private static Result<Chamada> Criar(Guid processo, ChaveLocal fase, Guid versao) =>
        Chamada.Criar(processo, fase, versao, 1, Publicacao.AddDays(1), Publicacao.AddDays(5), Publicacao);

    private static ChaveLocal Fase() => ChaveLocal.Criar("habilitacao").Value;

    private static Convocacao Convocar(Chamada chamada, Guid inscricao, GrupoDeVagasDeOrigem grupo) =>
        chamada.Convocar(inscricao, 1, grupo, TipoDaConvocacao.Vaga);
}
