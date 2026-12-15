namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ConfiguracaoLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class MotivosDasInclusoesDaRetificacaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_MotivoPublicadoRepetido_RecusaSegundaOcorrencia(bool emEtapa)
    {
        DeclaracoesDoDocumento anterior = DocumentoComMotivos();
        ConfiguracaoDeclarada configuracao = LerConfiguracao(anterior).Configuracao;
        MotivoNoDocumento publicado = emEtapa ? NaEtapa(0) : NaFase(0);
        MotivoNoDocumento repetido = publicado with { PosicaoNoDocumento = 1, JustificativaDaInclusao = "Justificativa válida para inclusão" };
        DeclaracoesDoDocumento documento = anterior with { MotivosDeDecisao = [publicado, repetido] };

        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosDaConfiguracaoLida(), configuracao, 2, [publicado]);

        lidas.Motivos.Should().BeEmpty();
        lidas.Recusas.Should().ContainSingle().Which.Causa.Field.Should().Be("/motivosDeDecisao/1");
        lidas.Recusas.Single().Causa.Error.Code.Should().Be(MotivoDeDecisaoErrorCodes.JaEscolhido);
    }

    [Fact]
    public void Ler_DuasInclusoesIguais_RecusaSegundaOcorrencia()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Documento(Fase(0, "inscricao"))));
        DeclaracoesDoDocumento documento = Documento(Fase(0, "inscricao")) with { MotivosDeDecisao = [NaFase(0), NaFase(1)] };

        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosDaConfiguracaoLida(), configuracao, 2);

        lidas.Motivos.Should().ContainSingle();
        lidas.Recusas.Should().ContainSingle().Which.Causa.Field.Should().Be("/motivosDeDecisao/1");
        lidas.Recusas.Single().Causa.Error.Code.Should().Be(MotivoDeDecisaoErrorCodes.JaEscolhido);
    }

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
