namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

internal sealed class CenarioDaTravaDasBancasNaRetificacao
{
    private readonly CenarioDeRetificacaoPublicada _cenario = Cenario();
    internal IComposicaoDaBancaRepository Composicao { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal List<string> Ordem { get; } = [];
    internal TimeProvider Relogio { get; } = Substitute.For<TimeProvider>();
    internal Guid BancaId => _cenario.Processo.Etapas.Single().Bancas.Single().Id;

    internal async Task<Result<string>> RetificarAsync(bool retirar, PrecondicaoIfMatch? precondicao = null, string motivo = "Retificação")
    {
        JsonObject anterior = Documento(_cenario);
        JsonObject enviado = anterior.DeepClone().AsObject();
        if (retirar) enviado["etapas"]![0]!["bancas"]!.AsArray().Clear();
        IEsquemaDoDocumentoDaConfiguracao esquema = PrepararServicos();
        RetificarProcessoSeletivoCommand comando = new(_cenario.Processo.Id, precondicao ?? PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), motivo,
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        (Result<string> resposta, _) = await _cenario.Servicos.RetificarAsync(comando, esquema, anterior, Composicao);
        return resposta;
    }
    private IEsquemaDoDocumentoDaConfiguracao PrepararServicos()
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        _cenario.Servicos.ComRelogio(Relogio);
        Composicao.When(item => item.TravarParaRetiradaAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())).Do(_ => Ordem.Add("trava"));
        Relogio.GetUtcNow().Returns(_ => RegistrarInstante());
        return esquema;
    }

    private DateTimeOffset RegistrarInstante()
    {
        Ordem.Add("instante");
        return Agora;
    }

}
