namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AtribuicaoDosCadastros;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A convocação do cadastro, com o prazo da chamada, e o que a pessoa convocada já guardou ou enviou.</summary>
internal sealed class MomentoDeAssumirDeTeste
{
    private readonly List<SituacaoDoPreenchimentoDaConvocacao> _situacoes = [];
    private readonly CadastroNaBanca _cadastro;

    internal MomentoDeAssumirDeTeste(CadastroNaBanca cadastro)
    {
        _cadastro = cadastro;
        Preenchimentos.ListarSituacoesAsync(cadastro.InscricaoId, Arg.Any<CancellationToken>()).Returns(_ => [.. _situacoes]);
    }

    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();
    internal IChamadasPublicadasReader Chamadas { get; } = Substitute.For<IChamadasPublicadasReader>();
    internal IPreenchimentoDaConvocacaoRepository Preenchimentos { get; } = Substitute.For<IPreenchimentoDaConvocacaoRepository>();

    internal ConferenciaDoMomentoDeAssumir Conferencia(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) =>
        new(new(Convocacoes, processos, codecs), Preenchimentos,
            new InicioDaAnaliseDaConvocacao(Chamadas, processos, codecs, DivulgacaoDeTeste.Fuso()));

    /// <summary>A chamada do cadastro, com o período de envio até <paramref name="fim"/>.</summary>
    internal void PublicarChamada(Guid processoId, DateTimeOffset fim) =>
        Chamadas.DoProcessoAsync(processoId, Arg.Any<CancellationToken>()).Returns([new ChamadaPublicadaView(_cadastro.ChamadaId, 1,
            BancaDePreAnaliseDeTeste.FaseDaChamada, _cadastro.VersaoConfiguracaoId, fim.AddDays(-5), fim.AddDays(-5), fim, Excluida: false)]);

    /// <summary>A chamada publicada, com o período até <paramref name="fim"/>, ao lado de outra convocação da mesma inscrição.</summary>
    internal void Convocar(Guid processoId, DateTimeOffset fim) =>
        Convocacoes.DaInscricaoAsync(_cadastro.InscricaoId, Arg.Any<CancellationToken>()).Returns(
            [Convocacao(Guid.CreateVersion7(), processoId, fim.AddYears(1)), Convocacao(_cadastro.ConvocacaoId, processoId, fim)]);

    internal void Guardar(string formulario, SituacaoDoPreenchimento situacao = SituacaoDoPreenchimento.Enviado, Guid? convocacaoId = null) =>
        _situacoes.Add(new(convocacaoId ?? _cadastro.ConvocacaoId, formulario, situacao,
            situacao == SituacaoDoPreenchimento.Enviado ? DateTimeOffset.UnixEpoch : null));

    private ConvocacaoView Convocacao(Guid id, Guid processoId, DateTimeOffset fim) =>
        new(id, _cadastro.ChamadaId, _cadastro.InscricaoId, 1, processoId, BancaDePreAnaliseDeTeste.FaseDaChamada, _cadastro.VersaoConfiguracaoId,
            new PeriodoDeEnvioView(fim.AddDays(-5), fim), new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "AC", "Ampla concorrência"));
}
