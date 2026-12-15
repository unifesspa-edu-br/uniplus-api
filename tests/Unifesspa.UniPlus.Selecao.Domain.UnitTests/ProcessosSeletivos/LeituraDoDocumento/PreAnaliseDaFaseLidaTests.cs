namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static DocumentoLidoDeTeste;

public sealed class PreAnaliseDaFaseLidaTests
{
    [Theory]
    [InlineData("Invalida", ChaveLocal.CodigoDeErro)]
    [InlineData("ausente", "ProcessoSeletivo.VinculoDePreAnaliseIncoerente")]
    public void Conferir_FaseLida_EntregaUmaRecusaNoCampoDeclarado(string chave, string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(Fase(0, "inscricao") with { EtapaDePreAnaliseChave = chave }));
        ConfiguracaoDeclarada configuracao = Configuracao(lidos);
        FieldError[] causas = [.. CausasQueImpedemCongelar.Declaracoes(lidos.Origem, Cronograma(lidos), EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, lidos.Origem)),
            .. ConferenciaDosVinculosDePreAnalise.Conferir(configuracao)];
        FieldError[] noCampo = [.. PonteiroNoDocumento.Converter(causas, lidos.Origem).Where(static causa => causa.Field == "/cronograma/fases/0/etapaDePreAnaliseChave")];
        noCampo.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
    }
}
