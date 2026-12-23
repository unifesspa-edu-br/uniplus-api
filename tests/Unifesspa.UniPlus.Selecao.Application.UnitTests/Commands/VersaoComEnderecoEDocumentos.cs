namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A versão da chamada em que a habilitação pergunta também o endereço de trabalho e exige três documentos: um laudo, sempre;
/// um comprovante de quem tem certa profissão; e um de quem mora no Pará, conforme a residência informada na inscrição.
/// </summary>
internal sealed class VersaoComEnderecoEDocumentos
{
    internal const string Endereco = "ENDERECO_DE_TRABALHO";
    internal const string UfDeResidencia = "UF_RESIDENCIA";

    /// <param name="laudoObrigatorio">Se o laudo, que todos veem, é obrigatório.</param>
    internal VersaoComEnderecoEDocumentos(bool laudoObrigatorio = false)
    {
        EnvelopeReidratado simples = CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario();
        FormularioProcesso formulario = simples.Configuracao.Coleta.Formularios[0];
        Laudo = Exigencia(formulario, "LAUDO").ComObrigatorio(laudoObrigatorio).Criar().Value!;
        DaProfissao = Exigencia(formulario, "CARTEIRA").Condicional([Condicao(CenarioDoRascunhoDaConvocacao.Dado, "Pescadora")]).Criar().Value!;
        DaResidencia = Exigencia(formulario, "RESIDENCIA").Condicional([Condicao(UfDeResidencia, "PA")]).Criar().Value!;
        Lida = new EnvelopeReidratado(Configuracao(simples.Configuracao, formulario), simples.Dados, simples.HashDocumento, simples.FusoHorario,
            retificacao: null, conformidade: null, simples.DadosDeCatalogo);
    }

    internal EnvelopeReidratado Lida { get; }

    internal DocumentoExigido Laudo { get; }

    internal DocumentoExigido DaProfissao { get; }

    internal DocumentoExigido DaResidencia { get; }

    internal static JsonElement EnderecoNoPara() => JsonSerializer.SerializeToElement(new
    {
        cep = "66010000",
        logradouro = "Rua Exemplo",
        bairro = "Bairro Modelo",
        cidade = new { codigoIbge = "1501402", uf = "PA" },
    });

    private ConfiguracaoPublicada Configuracao(ConfiguracaoPublicada simples, FormularioProcesso formulario)
    {
        DadoColetado endereco = DadoColetadoDeTeste.Coletando(Endereco, 1).ComRotulo("Endereço de trabalho").DoTipo(TipoDeCampo.Endereco)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).NoFormulario(formulario).Construir();
        return new ConfiguracaoPublicada(simples.Cronograma, simples.Avaliacao, simples.Vagas, Exigencias(),
            new ColetaDeclarada([.. simples.Coleta.Itens, endereco], [], simples.Coleta.Formularios, [], [], [], null), simples.DivulgacaoETaxa, null)
        {
            DonosDosDadosCalculados = [new(UfDeResidencia, FormularioDeTeste.CodigoDaInscricao)],
        };
    }

    private ExigenciasDeclaradas Exigencias() => new([Laudo, DaProfissao, DaResidencia],
        [.. new[] { Laudo, DaProfissao, DaResidencia }.Select(static (exigencia, ordem) => RegraDeComprovacao.CriarRegraDeDocumento(exigencia, ordem).Value!)]);

    private static DocumentoExigidoDeTeste Exigencia(FormularioProcesso formulario, string tipo) => DocumentoExigidoDeTeste.Novo()
        .NaFase(formulario.FaseId!.Value).NoFormulario(formulario.Codigo).ComTipo(tipo, tipo, "PESSOAL")
        .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!);

    private static CondicaoGatilho Condicao(string dado, string valor) =>
        CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;
}
