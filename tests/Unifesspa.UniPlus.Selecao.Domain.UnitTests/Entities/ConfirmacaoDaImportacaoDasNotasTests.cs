namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConfirmacaoDaImportacaoDasNotasTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Etapa = Guid.CreateVersion7();
    private static readonly OrigemDoAtoDaBanca Origem = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
    private static readonly DateTimeOffset Instante = new(2027, 1, 21, 18, 0, 0, TimeSpan.Zero);
    private static readonly string Resumo = new('a', 64);
    private static readonly AutoriaDoRegistro Autoria = new("conta-ficticia", "Servidora de Teste", Instante);

    [Fact]
    public void Registrar_DadosCompletos_GuardaEtapaOrigemAutoriaEResumo()
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = ConfirmacaoDaImportacaoDasNotas.Registrar(Processo, Etapa, Origem, Autoria, Resumo);

        confirmacao.Should().BeEquivalentTo(new
        {
            ProcessoSeletivoId = Processo,
            EtapaProcessoId = Etapa,
            Origem.TipoFaseOrigemId,
            Origem.VersaoConfiguracaoId,
            Origem.BancaId,
            ConfirmadaEm = Instante,
            ConfirmadaPorConta = "conta-ficticia",
            ConfirmadaPorNome = "Servidora de Teste",
            ResumoDasEntradas = Resumo,
        });
    }

    [Fact]
    public void Registrar_CalculoImpedido_FicaSemResumo() =>
        ConfirmacaoDaImportacaoDasNotas.Registrar(Processo, Etapa, Origem, Autoria, null)
            .ResumoDasEntradas.Should().BeNull();

    [Fact]
    public void Registrar_InstanteComFracaoDeMicrossegundo_GuardaSoOsMicrossegundos()
    {
        AutoriaDoRegistro comFracao = new("conta-ficticia", null, Instante.AddTicks(19));

        ConfirmacaoDaImportacaoDasNotas.Registrar(Processo, Etapa, Origem, comFracao, null)
            .ConfirmadaEm.Should().Be(Instante.AddMicroseconds(1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg")]
    public void Registrar_ResumoQueNaoEUmSha256_Recusa(string resumo) =>
        FluentActions.Invoking(() => ConfirmacaoDaImportacaoDasNotas.Registrar(Processo, Etapa, Origem, Autoria, resumo))
            .Should().Throw<ArgumentException>().WithParameterName("resumoDasEntradas");

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Registrar_SemProcessoOuSemEtapa_Recusa(bool semProcesso, bool semEtapa) =>
        FluentActions.Invoking(() => ConfirmacaoDaImportacaoDasNotas.Registrar(
                semProcesso ? Guid.Empty : Processo, semEtapa ? Guid.Empty : Etapa, Origem, Autoria, null))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void Registrar_SemInstante_Recusa() =>
        FluentActions.Invoking(() => ConfirmacaoDaImportacaoDasNotas.Registrar(
                Processo, Etapa, Origem, new("conta-ficticia", null, default), null))
            .Should().Throw<ArgumentOutOfRangeException>().WithParameterName("autoria");

    [Fact]
    public void Registrar_ConfirmacaoPostaNumaMensagem_NaoMostraResumoNemQuemConfirmou()
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = ConfirmacaoDaImportacaoDasNotas.Registrar(Processo, Etapa, Origem, Autoria, Resumo);

        string.Format(CultureInfo.InvariantCulture, "{0}", confirmacao)
            .Should().NotContainAny(Resumo, "conta-ficticia", "Servidora de Teste");
    }
}
