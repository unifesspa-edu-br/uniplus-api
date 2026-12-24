namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A data de referência da faixa etária no envio do formulário da chamada (ADR-0181). A inscrição fixou a primeira versão, que não
/// cita a faixa etária; a primeira retificação passa a pedir um documento de quem tem 18 anos, e a segunda, que a chamada fixou, só
/// muda a data. A candidata faz 18 anos entre as duas datas.
/// </summary>
public sealed class DataDeReferenciaNoEnvioDaConvocacaoTests
{
    private const string FaixaEtaria = "FAIXA_ETARIA";
    private const string Nascimento = "DATA_NASCIMENTO";
    private static readonly DateOnly DataAntesDosDezoito = new(2026, 1, 10);
    private static readonly DateOnly DataDepoisDosDezoito = new(2026, 1, 20);

    [Fact(DisplayName = "Vale a data da versão que passou a citar a faixa etária: a retificação que só muda a data não passa a exigir o documento")]
    public async Task Handle_RetificacaoAdiaAData_ValeAPrimeira()
    {
        CenarioDoEnvioDoFormulario cenario = Cenario(DataAntesDosDezoito, DataDepoisDosDezoito);

        (await CodigosAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Vale a data da versão que passou a citar a faixa etária: a retificação que só muda a data não dispensa o documento")]
    public async Task Handle_RetificacaoAntecipaAData_ValeAPrimeira()
    {
        CenarioDoEnvioDoFormulario cenario = Cenario(DataDepoisDosDezoito, DataAntesDosDezoito);

        (await CodigosAsync(cenario)).Should().Equal(InscricaoErrorCodes.DocumentoObrigatorioAusente);
    }

    [Fact(DisplayName = "A faixa etária que a inscrição já gravou prevalece sobre a data de qualquer versão")]
    public async Task Handle_FaixaEtariaGravada_Prevalece()
    {
        CenarioDoEnvioDoFormulario cenario = Cenario(DataAntesDosDezoito, DataAntesDosDezoito);
        cenario.Convocacao.EnviadoNaInscricao = Inscrita(cenario, idadeGravada: 18);

        (await CodigosAsync(cenario)).Should().Equal(InscricaoErrorCodes.DocumentoObrigatorioAusente);
    }

    [Fact(DisplayName = "A versão intermediária que não se lê recusa o envio de quem precisa da data dela")]
    public async Task Handle_VersaoIntermediariaIlegivel_RecusaSemGravar()
    {
        CenarioDoEnvioDoFormulario cenario = Cenario(DataAntesDosDezoito, DataDepoisDosDezoito);
        cenario.Convocacao.TornarIlegivel(1);

        (await CodigosAsync(cenario)).Should().Equal(ErrosCodecEnvelope.EnvelopeMalformado);
        await cenario.Convocacao.Preenchimentos.DidNotReceive().GravarEnvioAsync(Arg.Any<PreenchimentoDaConvocacao>(), Arg.Any<CancellationToken>());
    }

    private static async Task<IReadOnlyList<string>> CodigosAsync(CenarioDoEnvioDoFormulario cenario) =>
        [.. (await cenario.EnviarAsync()).Errors.Select(static e => e.Error.Code)];

    private static CenarioDoEnvioDoFormulario Cenario(DateOnly primeiraData, DateOnly dataDaChamada)
    {
        EnvelopeReidratado semCitacao = CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario();
        CenarioDoEnvioDoFormulario cenario = new(Versao(dataDaChamada), semCitacao, Versao(primeiraData));
        cenario.Convocacao.EnviadoNaInscricao = Inscrita(cenario, idadeGravada: null);
        return cenario;
    }

    private static FormularioDaInscricao Inscrita(CenarioDoEnvioDoFormulario cenario, int? idadeGravada) => CenarioDoRascunhoDaConvocacao.Gravado(
        CenarioDoRascunhoDaConvocacao.Resposta(Nascimento, "2008-01-15"),
        calculados: idadeGravada is { } idade ? CenarioDoRascunhoDaConvocacao.Resposta(FaixaEtaria, idade) : null,
        datas: idadeGravada is null ? null : new(StringComparer.Ordinal) { [FaixaEtaria] = DataDepoisDosDezoito },
        versaoFixada: cenario.Convocacao.PrimeiraVersaoId);

    private static EnvelopeReidratado Versao(DateOnly data)
    {
        EnvelopeReidratado simples = CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario();
        ConfiguracaoPublicada configuracao = simples.Configuracao;
        DocumentoExigido exigencia = DocumentoDeQuemTemDezoito(configuracao.Coleta.Formularios[0]);
        ConfiguracaoPublicada comExigencia = new(configuracao.Cronograma, configuracao.Avaliacao, configuracao.Vagas,
            new ExigenciasDeclaradas([exigencia], [RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]),
            configuracao.Coleta, configuracao.DivulgacaoETaxa, null)
        {
            DatasDeReferenciaDosDados = [new DatasDeReferenciaDosDados.DataDoDado(FaixaEtaria, data, null)],
            DonosDosDadosCalculados = [new(FaixaEtaria, FormularioDeTeste.CodigoDaInscricao)],
        };
        return new EnvelopeReidratado(comExigencia, simples.Dados, simples.HashDocumento, simples.FusoHorario,
            retificacao: null, conformidade: null, simples.DadosDeCatalogo);
    }

    private static DocumentoExigido DocumentoDeQuemTemDezoito(FormularioProcesso formulario) => DocumentoExigidoDeTeste.Novo()
        .NaFase(formulario.FaseId!.Value).NoFormulario(formulario.Codigo).ComTipo("TITULO", "TITULO", "PESSOAL")
        .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)
        .Condicional([CondicaoGatilho.Criar(0, FaixaEtaria, Operador.MaiorIgual, JsonSerializer.SerializeToElement(18)).Value!]).Criar().Value!;
}
