namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ComprovanteDoRecursoTests
{
    [Fact(DisplayName = "O comprovante mostra quem recorreu, a decisão contestada, a justificativa e o nome do termo aceito")]
    public async Task ObterComprovante_DaVersaoQueVale_MostraOConteudo()
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());

        ComprovanteDoRecursoDto comprovante = (await cenario.ObterComprovante(1)).Value!;

        (comprovante.Nome, comprovante.NumeroInscricao, comprovante.Vale).Should().Be((PersonasDeTeste.NomeFernandaDrumond, "000001", true));
        comprovante.Decisoes.Should().Equal("Classificação");
        comprovante.Secoes.SelectMany(static s => s.Itens).Should().ContainSingle().Which.Valor!.Value.GetString().Should().Be(CenarioDoRecurso.Texto);
        comprovante.Termos.Should().ContainSingle().Which.Should().Match<TermoAceitoDoComprovanteDto>(static t =>
            t.Codigo == "CIENCIA_RECURSO_ADMINISTRATIVO" && t.Nome != t.Codigo);
    }

    [Fact(DisplayName = "A justificativa em parágrafos é aceita e sai no comprovante com as quebras de linha enviadas")]
    public async Task ObterComprovante_JustificativaEmParagrafos_MantemAsQuebras()
    {
        const string paragrafos = "A nota de redação está errada.\n\nO boletim traz outro valor.\r\nPeço a revisão.";
        CenarioDoRecurso cenario = new();

        (await cenario.Apresentar(CenarioDoRecurso.Pedido(paragrafos))).Errors.Should().BeEmpty();

        (await cenario.ObterComprovante(1)).Value!.Secoes.SelectMany(static s => s.Itens)
            .Should().ContainSingle().Which.Valor!.Value.GetString().Should().Be(paragrafos);
    }

    [Fact(DisplayName = "A versão que o recurso não tem não é encontrada")]
    public async Task ObterComprovante_VersaoInexistente_NaoEncontra()
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());

        (await cenario.ObterComprovante(2)).Error!.Code.Should().Be(RecursoErrorCodes.VersaoNaoEncontrada);
    }

    [Theory(DisplayName = "A pergunta que a condição escondeu não aparece no comprovante; a mostrada e não respondida aparece")]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task ObterComprovante_PerguntaCondicionada_SoApareceQuandoFoiMostrada(bool querDetalhar, bool aparece)
    {
        CenarioDoRecurso cenario = new(ajustarAColeta: PerguntaCondicionadaNoRecurso.Acrescentar);
        RecursoRequest pedido = CenarioDoRecurso.Pedido();
        Dictionary<string, JsonElement> respostas = new(pedido.Respostas!, StringComparer.Ordinal)
        {
            [PerguntaCondicionadaNoRecurso.QuerDetalhar] = JsonSerializer.SerializeToElement(querDetalhar),
        };

        (await cenario.Apresentar(pedido with { Respostas = respostas })).Errors.Should().BeEmpty();

        IEnumerable<string> rotulos = (await cenario.ObterComprovante(1)).Value!.Secoes.SelectMany(static s => s.Itens).Select(static i => i.Rotulo);
        rotulos.Contains(PerguntaCondicionadaNoRecurso.Detalhe).Should().Be(aparece);
    }

    [Fact(DisplayName = "A pergunta sem resposta aparece com o rótulo e sem o campo valor")]
    public async Task Secoes_PerguntaSemResposta_SaiSemOValor()
    {
        CenarioDoRecurso cenario = new();
        await cenario.Apresentar(CenarioDoRecurso.Pedido());
        Result<RecursoLido> lido = await cenario.Consulta.ObterAsync(CenarioDoRecurso.ProcessoId, cenario.Prazo.Id, CancellationToken.None);
        DadosDaVersao dados = DadosDaVersao.DosFormularios(lido.Value!.Resultado.Envelope, [lido.Value.Resultado.Formulario]);
        Dictionary<string, JsonElement> semResposta = new(StringComparer.Ordinal) { [CenarioDoRecurso.Justificativa] = JsonSerializer.SerializeToElement<string?>(null) };

        ItemDoComprovanteDto item = ItensDoComprovante
            .Secoes(semResposta, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), dados, FormaDoIdentificador.Completo)
            .SelectMany(static s => s.Itens).Should().ContainSingle().Subject;

        item.Rotulo.Should().Be("Justificativa do recurso");
        JsonSerializer.SerializeToElement(item, JsonSerializerOptions.Web).TryGetProperty("valor", out _).Should().BeFalse();
    }
}
