namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

internal sealed class CenarioDoRecursoDeUmaChamada
{
    internal static readonly byte[] Psr = CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr);
    internal static readonly Guid VersaoDoPrazo = Guid.CreateVersion7();

    internal readonly CenarioDoEncaminhamento Cenario = new();
    internal readonly Guid Processo = Guid.CreateVersion7();
    internal readonly Guid Inscricao = Guid.CreateVersion7();
    internal readonly Guid Chamada = Guid.CreateVersion7();
    private readonly List<ConvocacaoView> _convocacoes = [];
    internal readonly HabilitacaoComRecursoDeTeste Habilitacao = new();

    internal CenarioDoRecursoDeUmaChamada()
    {
        Cenario.ModoAutomatico();
        Cenario.Convocacoes.DaInscricaoAsync(Inscricao, Arg.Any<CancellationToken>()).Returns(_convocacoes);
        Cenario.Convocacoes.DasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => _convocacoes.Where(convocacao => chamada.ArgAt<IReadOnlyCollection<Guid>>(0).Contains(convocacao.InscricaoId)).ToArray());
    }

    internal Guid Convocar(Guid chamada, ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = Edital(Processo, Psr);
        EnvelopeReidratado lido = new EnvelopeCodec().Reidratar(versao).ValorEsperado();
        Cenario.Processos.ObterVersaoDoProcessoAsync(Processo, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        Cenario.LeitorDaChamada.LeAVersao(Arg.Any<string>()).Returns(true);
        Cenario.LeitorDaChamada.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(
            configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo)));
        _convocacoes.Add(new(
            Guid.CreateVersion7(), chamada, Inscricao, 1, Processo, HabilitacaoComRecursoDeTeste.ChaveDaFase, versao.Id,
            new(PublicadoEm.AddDays(-5), PublicadoEm.AddDays(-3)), new(Guid.CreateVersion7(), "LB_PPI", "Modalidade de teste")));
        return versao.Id;
    }

    internal JulgamentoDeRecurso ComRecurso(Guid etapa, TipoMotivoDeDecisao tipo) => ComRecurso(LugarDaDecisao.DaEtapa(etapa), tipo);

    internal JulgamentoDeRecurso ComRecurso(LugarDaDecisao lugar, TipoMotivoDeDecisao tipo)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            Processo, Inscricao, DecisaoContestada.Criar(lugar, tipo, alvo: null, Chamada),
            Cenario.Relogio.GetUtcNow());
        Cenario.Recorrer(julgamento, Fim, VersaoDoPrazo);
        return julgamento;
    }

    internal IEnumerable<object?> Motivos() => Cenario.Logger.Registros.Select(static registro =>
        registro.Propriedades.Single(static propriedade => propriedade.Key == "Motivo").Value);
}
