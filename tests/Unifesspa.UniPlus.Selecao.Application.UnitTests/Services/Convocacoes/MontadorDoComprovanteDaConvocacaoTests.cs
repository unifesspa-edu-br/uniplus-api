namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Convocacoes;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MontadorDoComprovanteDaConvocacaoTests
{
    private const string Habilitacao = CenarioDoRascunhoDaConvocacao.Formulario;
    private const string DadoDaHabilitacao = CenarioDoRascunhoDaConvocacao.Dado;
    private const string DadoDaInscricao = "APELIDO";

    private readonly CenarioDoRascunhoDaConvocacao _cenario = new(FormularioDaInscricaoDeTeste.EnvelopeCom(
        new FormularioDaInscricaoDeTeste(Habilitacao, Obrigatorio: true, [DadoDaHabilitacao], ["VERACIDADE"]),
        new FormularioDaInscricaoDeTeste(FormularioDeTeste.CodigoDaInscricao, Obrigatorio: true, [DadoDaInscricao], [])));

    [Fact(DisplayName = "As seções do comprovante da convocação são as do formulário enviado, e não as da inscrição")]
    public async Task Montar_SecoesSaoAsDoFormularioDaConvocacao()
    {
        ComprovanteDaConvocacaoDto dto = await MontarAsync(new ComprovanteNaPosicao(await EmitirAsync(), 1, 1));

        dto.Formulario.Secoes.SelectMany(static s => s.Itens).Should().ContainSingle()
            .Which.Valor!.Value.GetString().Should().Be("Pescadora");
        dto.Formulario.TermosAceitos.Should().ContainSingle().Which.Nome.Should().Be($"Termo VERACIDADE do formulário {Habilitacao}");
        dto.Formulario.Documentos.Should().ContainSingle().Which.Situacao.Should().Be("Atendido");
    }

    [Fact(DisplayName = "O titular sai com o nome gravado no comprovante e com o CPF mascarado e completo")]
    public async Task Montar_TitularDoComprovante()
    {
        ComprovanteDaConvocacaoDto dto = await MontarAsync(new ComprovanteNaPosicao(await EmitirAsync(), 1, 1));

        dto.Candidato.Should().Be(new CandidatoDoComprovanteDto(
            "Fernanda Drumond", null, false, PersonasDeTeste.FernandaDrumond.Mascarado, PersonasDeTeste.FernandaDrumond.Valor));
    }

    [Fact(DisplayName = "O comprovante informa a convocação, com o curso da versão da chamada e a modalidade gravada no envio")]
    public async Task Montar_Convocacao()
    {
        ComprovanteDaConvocacaoDto dto = await MontarAsync(new ComprovanteNaPosicao(await EmitirAsync(), 1, 1));

        dto.Convocacao.Should().Be(new ConvocacaoNoComprovanteDto(
            _cenario.ConvocacaoId, (await PedidoAsync()).Convocacao.Convocacao.FaseChave, _cenario.Oferta.OfertaCursoOrigemId,
            _cenario.Oferta.Nome, "LI_EP", "Escola pública"));
        dto.Processo.NomeDoProcesso.Should().Be("PSR 2027");
    }

    [Fact(DisplayName = "O envio traz o número, o instante e o código de verificação do comprovante, na posição lida")]
    public async Task Montar_EnvioEPosicao()
    {
        ComprovanteInscricao comprovante = await EmitirAsync();

        InscricaoNoComprovanteDaConvocacaoDto inscricao = (await MontarAsync(new ComprovanteNaPosicao(comprovante, 1, 2))).Inscricao;

        (inscricao.InscricaoId, inscricao.Numero, inscricao.Total, inscricao.Vale, inscricao.NumeroAnterior, inscricao.NumeroSeguinte)
            .Should().Be((_cenario.InscricaoId, 1, 2, false, (int?)null, (int?)2));
        (inscricao.Envio.NumeroInscricao, inscricao.Envio.EnviadoEm, inscricao.Envio.HashIntegridade)
            .Should().Be(("000123", comprovante.Instante, comprovante.HashIntegridade));
    }

    private async Task<FormularioDeUmaConvocacao> PedidoAsync() => (await _cenario.Acesso().ObterFormularioAsync(
        _cenario.ProcessoId, new(_cenario.ConvocacaoId, Habilitacao), _cenario.Usuario, CancellationToken.None)).Value!;

    private async Task<ComprovanteDaConvocacaoDto> MontarAsync(ComprovanteNaPosicao posicao)
    {
        _cenario.Processos.ObterNomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns("PSR 2027");
        return await new MontadorDoComprovanteDaConvocacao(_cenario.Processos)
            .MontarAsync(await PedidoAsync(), posicao, CancellationToken.None);
    }

    private async Task<ComprovanteInscricao> EmitirAsync()
    {
        FormularioDeUmaConvocacao pedido = await PedidoAsync();
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(),
            [new AceiteDeTermo(Habilitacao, "VERACIDADE", Guid.CreateVersion7(), new string('a', 64))]);
        DocumentoDoComprovante documento = new(Guid.CreateVersion7(), "LAUDO_MEDICO", "Laudo médico", true, "SATISFEITA", null, null,
            [new ArquivoDoComprovante(new string('b', 64), 2048, "PDF")]);

        return ComprovanteInscricao.EmitirDaConvocacao(_cenario.InscricaoId, "000123", CenarioDoRascunhoDaConvocacao.Inicio.AddDays(1),
            preenchimento, new Dictionary<string, JsonElement>(), [documento],
            new ConvocacaoDoComprovante(pedido.Convocacao.Convocacao.Id, Habilitacao,
                pedido.Convocacao.Convocacao.VersaoConfiguracaoId, new("LI_EP", "Escola pública")));
    }

    private static Dictionary<string, JsonElement> Respostas() => new(StringComparer.Ordinal)
    {
        [ConjuntoBasicoDaInscricao.Nome] = JsonSerializer.SerializeToElement("Fernanda Drumond"),
        [DadoDaHabilitacao] = JsonSerializer.SerializeToElement("Pescadora"),
        [DadoDaInscricao] = JsonSerializer.SerializeToElement("Nanda"),
    };
}
