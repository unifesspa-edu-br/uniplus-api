namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class PrazoDeRecursoTests
{
    // Segunda-feira, 25/01/2027, às 14h em Marabá.
    private static readonly DateTimeOffset PublicadoEm = new(2027, 1, 25, 14, 0, 0, TimeSpan.FromHours(-3));

    [Fact(DisplayName = "O prazo aberto guarda o ato, a versão e os instantes em UTC")]
    public void Abrir_GuardaOAtoAVersaoEOsInstantesEmUtc()
    {
        AtoDoProcesso ato = Ato();
        Guid versao = Guid.CreateVersion7();

        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(ato, versao, Periodo(PublicadoEm));

        (prazo.ProcessoSeletivoId, prazo.AtoId, prazo.VersaoConfiguracaoId).Should().Be((ato.ProcessoSeletivoId, ato.Id, versao));
        prazo.Periodo.Should().Be(Periodo(PublicadoEm));
        new[] { prazo.InicioDaAdmissao, prazo.InicioDaContagem, prazo.FimExclusivo }.Should().OnlyContain(static instante => instante.Offset == TimeSpan.Zero);
    }

    [Fact(DisplayName = "A correção de um ato não abre prazo")]
    public void Abrir_Correcao_Lanca()
    {
        Action abrir = () => PrazoDeRecurso.Abrir(Ato(Guid.CreateVersion7()), Guid.CreateVersion7(), Periodo(PublicadoEm));

        abrir.Should().Throw<ArgumentException>().WithMessage("A correção de um ato não abre prazo de recurso.*");
    }

    [Fact(DisplayName = "O prazo que não começa na publicação do ato é recusado")]
    public void Abrir_ForaDaPublicacao_Lanca()
    {
        Action abrir = () => PrazoDeRecurso.Abrir(Ato(), Guid.CreateVersion7(), Periodo(PublicadoEm.AddMinutes(1)));

        abrir.Should().Throw<ArgumentException>().WithMessage("O prazo de recurso começa na publicação do ato que o abre.*");
    }

    [Fact(DisplayName = "O ato publicado numa fração de microssegundo abre o prazo, na precisão que o banco guarda")]
    public void Abrir_AtoEmFracaoDeMicrossegundo_AbreOPrazo()
    {
        DateTimeOffset comFracao = PublicadoEm.AddTicks(7);

        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(Ato(publicadoEm: comFracao), Guid.CreateVersion7(), Periodo(comFracao));

        prazo.InicioDaAdmissao.Should().Be(PublicadoEm);
    }

    [Theory(DisplayName = "O prazo termina no instante exato do fim gravado, e não antes")]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void TerminouEm_ContaOInstanteDoFim(int microssegundosDepoisDoFim, bool terminou)
    {
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(Ato(), Guid.CreateVersion7(), Periodo(PublicadoEm));

        prazo.Periodo.TerminouEm(prazo.FimExclusivo.AddMicroseconds(microssegundosDepoisDoFim)).Should().Be(terminou);
    }

    internal static PrazoDeRecurso PrazoAberto() => PrazoDeRecurso.Abrir(Ato(), Guid.CreateVersion7(), Periodo(PublicadoEm));

    private static PeriodoDoPrazoDeRecurso Periodo(DateTimeOffset admissao) => new(admissao, PublicadoEm.AddHours(10), PublicadoEm.AddHours(58));

    private static AtoDoProcesso Ato(Guid? corrige = null, DateTimeOffset? publicadoEm = null) => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "RESULTADO", "Resultado", "5/2027", new DateOnly(2027, 1, 25), "Diretor do CEPS", "ceps",
            "psm-medicina-2027", Guid.CreateVersion7(), [], AtoCorrigidoId: corrige, MotivoDaCorrecao: corrige is null ? null : "Erro de digitação"),
        publicadoEm ?? PublicadoEm).Value!;
}
