namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O prazo de cada formulário conferido e o que a devolução impede de enviar de novo. Dados fictícios.</summary>
public sealed class FormulariosDaPreAnaliseParaDevolverTests
{
    private const string Habilitacao = "HABILITACAO";

    private static readonly DateTimeOffset Instante = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);

    // O envio fica bloqueado só com «Não» declarado, prazo aberto e formulário já enviado nesta convocação.
    [Theory]
    [InlineData(false, true, 1, true)]
    [InlineData(false, false, 1, false)]
    [InlineData(true, true, 1, false)]
    [InlineData(null, true, 1, false)]
    [InlineData(false, true, -1, false)]
    public async Task Descrever_NovoEnvioBloqueado_SoComNaoPrazoAbertoEFormularioEnviado(
        bool? permite, bool enviadoNesta, int diasAteOFim, bool bloqueado)
    {
        EncaminhamentoDaConvocacao encaminhamento = Encaminhar();
        FormularioProcesso formulario = ApoioDoFormularioApresentado.Formulario(Habilitacao, Guid.CreateVersion7(), comComprovacao: true);
        formulario.DeclararEnvioComOCadastroEmAnalise(permite);
        IComprovanteDaInscricaoRepository comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
        ComprovanteInscricao emitido = Emitido(
            encaminhamento.InscricaoId, enviadoNesta ? encaminhamento.ConvocacaoId : Guid.CreateVersion7());
        comprovantes.ListarDaInscricaoAsync(encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns([emitido]);
        DateTimeOffset fim = Instante.AddDays(diasAteOFim);

        IReadOnlyList<FormularioDaDevolucaoDto> descritos = await new FormulariosDaPreAnaliseParaDevolver(comprovantes)
            .DescreverAsync([new(formulario, new(null, fim))], encaminhamento, Instante, CancellationToken.None);

        descritos.Should().Equal(new FormularioDaDevolucaoDto(Habilitacao, formulario.Titulo, fim, diasAteOFim < 0, bloqueado));
    }

    private static EncaminhamentoDaConvocacao Encaminhar()
    {
        Guid banca = Guid.CreateVersion7();
        return EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC"), banca, banca, Instante);
    }

    private static ComprovanteInscricao Emitido(Guid inscricaoId, Guid convocacaoId) => ComprovanteInscricao.EmitirDaConvocacao(
        inscricaoId, "000123", Instante.AddDays(-2),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), [],
        new(convocacaoId, Habilitacao, Guid.CreateVersion7(), new("AC", "Ampla concorrência"), null));
}
