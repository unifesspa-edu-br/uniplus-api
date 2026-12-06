namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

public sealed class CodigoDoCalculoIgualAoDaColetaTests
{
    [Theory]
    [InlineData("dado coletado")]
    [InlineData("grupo")]
    [InlineData("campo de grupo")]
    public void ConferirPublicacao_CodigoDoCalculoIgualAoDaColeta_DevolveCausa(string parte)
    {
        ColetaLida coleta = LerDocumento(parte);
        FieldError[] causas = CausasDaPublicacao(coleta);

        FieldError causa = causas.Should().ContainSingle(causa => causa.Error.Code == ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado).Subject;
        causa.Field.Should().Be("coleta.calculosDosDados[0].codigoDoDado");
        PonteiroNoDocumento.Converter(causa.Field, coleta.Origem).Should().Be("/coleta/calculosDosDados/0/codigoDoDado");
    }

    [Fact]
    public void ConferirPublicacao_DoisCalculosComCodigosDaColeta_DevolveAsDuasCausas()
    {
        ColetaLida coleta = LerDoisCalculos();
        FieldError[] causas = [.. CausasDaPublicacao(coleta).Where(causa => causa.Error.Code == ConfiguracaoDerivacaoDadoErrorCodes.CodigoDadoDuplicado)];

        causas.Select(causa => PonteiroNoDocumento.Converter(causa.Field, coleta.Origem)).Should().Equal(
            "/coleta/calculosDosDados/0/codigoDoDado", "/coleta/calculosDosDados/1/codigoDoDado");
    }

    [Fact]
    public void Avaliar_PainelComCalculoIgualAoDado_ApontaPendencia()
    {
        ColetaLida coleta = LerDocumento("dado coletado");
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        ConfiguracaoDeclarada configuracao = Configuracao(processo, coleta);

        ItensDaColetaDeDados.Avaliar(configuracao, CadastrosDeTeste.Para(processo))
            .Should().ContainSingle(item => item.Codigo == "derivacao_codigo_distinto_da_coleta").Which.Ok.Should().BeFalse();
    }

    private static ColetaLida LerDoisCalculos()
    {
        DeclaracoesDoDocumento documento = new(DocumentoLidoDeTeste.Identificacao(), Fases())
        {
            Formularios = [DoFormulario(0).ComItens(Item(0, Renda, 1), Item(1, Escolaridade, 2))],
            CalculosDosDados = [Calculo(0, Renda, new RegraDoCalculoNoDocumento(0, null, null)),
                Calculo(1, Escolaridade, new RegraDoCalculoNoDocumento(0, null, null))],
        };
        return Ler(documento, CadastrosDaColeta());
    }

    private static ColetaLida LerDocumento(string parte)
    {
        FormularioNoDocumento formulario = parte switch
        {
            "dado coletado" => DoFormulario(0).ComItens(Item(0, Renda, 1)),
            "grupo" => DoFormulario(0).ComGrupos(Grupo(0, Renda, 1, Item(0, RendaDoMembro, 1))),
            "campo de grupo" => DoFormulario(0).ComGrupos(Grupo(0, "FAMILIARES", 1, Item(0, Renda, 1))),
            _ => throw new ArgumentOutOfRangeException(nameof(parte)),
        };
        DeclaracoesDoDocumento documento = new(DocumentoLidoDeTeste.Identificacao(), Fases())
        {
            Formularios = [formulario],
            CalculosDosDados = [Calculo(0, Renda, new RegraDoCalculoNoDocumento(0, null, null))],
        };
        return Ler(documento, CadastrosDaColeta());
    }

    private static FieldError[] CausasDaPublicacao(ColetaLida coleta)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        return [.. CausasQueImpedemCongelar.De(Configuracao(processo, coleta), CadastrosDeTeste.Para(processo))];
    }

    private static ConfiguracaoDeclarada Configuracao(ProcessoSeletivo processo, ColetaLida coleta)
    {
        ConfiguracaoDeclarada original = processo.Declaracao();
        return new(original.Identidade, original.Cronograma, original.Avaliacao,
            original.Vagas, original.Exigencias, coleta.Coleta, original.DivulgacaoETaxa)
        { Origem = coleta.Origem };
    }
}
