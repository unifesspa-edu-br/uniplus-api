namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ConfiguracaoLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class MotivosDasInclusoesDaRetificacaoTests
{
    [Fact]
    public void Ler_MotivoNovoEmFaseExistente_AdotaNaVersaoInformada()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Documento(Fase(0, "inscricao"))));
        DeclaracoesDoDocumento documento = Documento(Fase(0, "inscricao")) with { MotivosDeDecisao = [NaFase(0)] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosDaConfiguracaoLida(), configuracao, 2);
        lidas.Motivos.Should().ContainSingle().Which.Escolhido.Vigencia.VersaoDoEditalDeEntrada.Should().Be(2);
    }

    [Fact]
    public void Ler_MotivoNovoEmEtapaExistente_ResolveLugar()
    {
        DeclaracoesDoDocumento anterior = DocumentoComMotivos();
        ConfiguracaoDeclarada configuracao = LerConfiguracao(anterior).Configuracao;
        DeclaracoesDoDocumento documento = anterior with { MotivosDeDecisao = [NaEtapa(0)] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosDaConfiguracaoLida(), configuracao, 2);
        lidas.Recusas.Should().BeEmpty();
        lidas.Motivos.Should().ContainSingle().Which.Escolhido.Lugar.EtapaProcessoId.Should().Be(configuracao.Avaliacao.Etapas.Single().Id);
    }

    [Fact]
    public void Ler_MotivoEmFaseNova_AdotaNaVersaoInformadaSemJustificativa()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Documento(Fase(0, "inscricao"))));
        DeclaracoesDoDocumento documento = Documento(Fase(0, "inscricao"), Fase(1, "nova", "RESULTADO")) with
        { MotivosDeDecisao = [NaFase(0, "nova")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosDaConfiguracaoLida(), configuracao, 4);
        lidas.Motivos.Should().ContainSingle();
        lidas.Motivos.Single().Escolhido.Vigencia.VersaoDoEditalDeEntrada.Should().Be(4);
        lidas.Motivos.Single().Escolhido.JustificativaDaInclusao.Should().BeNull();
    }

    [Fact]
    public void Ler_MotivoPublicadoEmFaseExistente_NaoAdotaComoInclusao()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Documento(Fase(0, "inscricao"))));
        DeclaracoesDoDocumento documento = Documento(Fase(0, "inscricao")) with { MotivosDeDecisao = [NaFase(0)] };
        InclusoesDaRetificacao.Ler(documento, CadastrosDaConfiguracaoLida(), configuracao, 2, documento.MotivosDeDecisao).Motivos.Should().BeEmpty();
    }

    [Fact]
    public void Ler_MotivoDesconhecidoEmFaseNova_PreservaPosicaoEnviada()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Documento(Fase(0, "inscricao"))));
        DeclaracoesDoDocumento documento = Documento(Fase(0, "inscricao"), Fase(1, "nova", "RESULTADO")) with
        { MotivosDeDecisao = [NaFase(3, "nova", "AUSENTE")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosDaConfiguracaoLida(), configuracao, 2);
        lidas.Recusas.Should().ContainSingle().Which.Causa.Field.Should().Be("/motivosDeDecisao/3/codigo");
    }
}
