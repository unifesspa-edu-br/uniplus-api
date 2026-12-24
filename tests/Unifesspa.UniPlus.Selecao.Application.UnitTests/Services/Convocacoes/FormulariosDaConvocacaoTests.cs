namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FormulariosDaConvocacaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = Inicio.AddDays(5);

    [Fact(DisplayName = "A convocação pede só os formulários obrigatórios da fase da chamada, com o período dela")]
    public void De_FormulariosDaFase_PedeSoOsObrigatorios()
    {
        EnvelopeReidratado versaoLida = Versao();
        VersaoConfiguracao fixada = Abrir();

        ConvocacaoDaPessoa daPessoa = FormulariosDaConvocacao.De(Convocacao(versaoLida, fixada), Lidas((fixada, versaoLida))).Value!;

        daPessoa.Formularios.Should().ContainSingle();
        daPessoa.Formularios[0].Formulario.Codigo.Valor.Should().Be("HABILITACAO");
        daPessoa.Formularios[0].Prazo.Should().Be(new JanelaDeTempo(Inicio, Fim));
    }

    [Fact(DisplayName = "O fim declarado no formulário é adiado pela retificação publicada antes dele")]
    public void De_FimDeclaradoAdiadoDepois_ValeOFimAdiado()
    {
        EnvelopeReidratado daChamada = Versao(fimDeclarado: Fim);
        VersaoConfiguracao fixada = Abrir();
        VersaoConfiguracao retificada = VersaoConfiguracao.Suceder(
            fixada, Documento(), Guid.CreateVersion7(), "user-conta-1", Inicio.AddDays(1));

        ConvocacaoDaPessoa daPessoa = FormulariosDaConvocacao.De(
            Convocacao(daChamada, fixada),
            Lidas((fixada, daChamada), (retificada, Versao(fimDeclarado: Fim.AddDays(3))))).Value!;

        daPessoa.Formularios[0].Prazo.Fim.Should().Be(Fim.AddDays(3));
    }

    [Fact(DisplayName = "Sem fim declarado, vale o da chamada e as versões posteriores não são lidas")]
    public void De_SemFimDeclarado_NaoLeVersoesPosteriores()
    {
        EnvelopeReidratado daChamada = Versao();
        VersaoConfiguracao fixada = Abrir();
        VersaoConfiguracao retificada = VersaoConfiguracao.Suceder(
            fixada, Documento(), Guid.CreateVersion7(), "user-conta-1", Inicio.AddDays(1));
        IRegistroCodecsEnvelope registro = Registro((fixada, daChamada));

        ConvocacaoDaPessoa daPessoa = FormulariosDaConvocacao.De(
            Convocacao(daChamada, fixada), new VersoesDoProcessoLidas([fixada, retificada], registro, BancasDaUnidade.Nenhuma)).Value!;

        daPessoa.Formularios[0].Prazo.Fim.Should().Be(Fim);
        registro.DidNotReceive().Reidratar(retificada);
    }

    private static EnvelopeReidratado Versao(DateTimeOffset? fimDeclarado = null)
    {
        EnvelopeReidratado versaoLida = FormularioDaInscricaoDeTeste.EnvelopeCom(
            new("HABILITACAO", Obrigatorio: true, [], []),
            new("DECLARACAO_FACULTATIVA", Obrigatorio: false, [], []));
        versaoLida.Configuracao.Coleta.Formularios.Single(static f => f.Codigo.Valor == "HABILITACAO")
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, fimDeclarado));
        return versaoLida;
    }

    private static ConvocacaoView Convocacao(EnvelopeReidratado versaoLida, VersaoConfiguracao fixada)
    {
        FormularioProcesso habilitacao = versaoLida.Configuracao.Coleta.Formularios[0];
        string fase = versaoLida.Configuracao.Cronograma.CronogramaFases.Single(f => f.Id == habilitacao.FaseId).Chave.Valor;
        return new ConvocacaoView(
            Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 1, fixada.ProcessoSeletivoId, fase, fixada.Id,
            new PeriodoDeEnvioView(Inicio, Fim), new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "LB_EP", "Baixa renda e escola pública"));
    }

    private static DocumentoCongelado Documento() =>
        new(Encoding.UTF8.GetBytes("{}"), "0.0.22", "canonical-json/sha256@v1", new string('a', 64));

    private static VersaoConfiguracao Abrir() =>
        VersaoConfiguracao.Abrir(Guid.CreateVersion7(), Documento(), Guid.CreateVersion7(), "user-conta-1", Inicio.AddDays(-30));

    private static VersoesDoProcessoLidas Lidas(params (VersaoConfiguracao Versao, EnvelopeReidratado Lida)[] versoes) =>
        new([.. versoes.Select(static v => v.Versao)], Registro(versoes), BancasDaUnidade.Nenhuma);

    private static IRegistroCodecsEnvelope Registro(params (VersaoConfiguracao Versao, EnvelopeReidratado Lida)[] versoes)
    {
        IRegistroCodecsEnvelope registro = Substitute.For<IRegistroCodecsEnvelope>();
        registro.LeAVersao(Arg.Any<string>()).Returns(true);
        foreach ((VersaoConfiguracao versao, EnvelopeReidratado versaoLida) in versoes)
        {
            registro.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(versaoLida));
        }

        return registro;
    }
}
