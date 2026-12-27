namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;

/// <summary>Uma pessoa convocada, com o número que a inscrição dela tem.</summary>
internal sealed record ConvocadoDeTeste(Guid InscricaoId, Guid ConvocacaoId, string NumeroInscricao);

/// <summary>Grava, no processo publicado, a chamada da habilitação com pessoas fictícias, os envios e os encaminhamentos delas.</summary>
internal sealed class ConvocadosDaChamadaDeTeste(UniPlusDbContext db, Chamada chamada, IReadOnlyList<ConvocadoDeTeste> convocados, string modalidade)
{
    internal const string Ampla = "AC";

    internal Chamada Chamada => chamada;

    /// <summary>As pessoas na ordem do número da inscrição.</summary>
    internal IReadOnlyList<ConvocadoDeTeste> Pessoas => convocados;

    /// <summary>Todas as pessoas são convocadas na mesma modalidade; a inscrição já gravada, quando dada, é convocada junto.</summary>
    internal static async Task<ConvocadosDaChamadaDeTeste> ConvocarAsync(
        UniPlusDbContext db, ProcessoSeletivo processo, int numero, int pessoas, string modalidade = Ampla, Guid? jaInscrita = null)
    {
        Guid versao = await db.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processo.Id).Select(static v => v.Id).SingleAsync();
        InscricaoRecord[] inscricoes = await GravarEReunirInscricoesAsync(db, processo.Id, pessoas, jaInscrita);
        Guid oferta = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
        Chamada nova = NovaChamada(processo.Id, versao, FaseDaChamada, numero);
        IReadOnlyList<Guid> convocacoes = await GravarChamadaAsync(db, nova, () => Grupo(oferta, modalidade), [.. inscricoes.Select(static inscricao => inscricao.Id)]);

        return new(db, nova, [.. inscricoes
            .Zip(convocacoes, static (inscricao, convocacao) => new ConvocadoDeTeste(inscricao.Id, convocacao, inscricao.NumeroInscricao!))
            .OrderBy(static convocado => convocado.NumeroInscricao, StringComparer.Ordinal)], modalidade);
    }

    private static async Task<InscricaoRecord[]> GravarEReunirInscricoesAsync(
        UniPlusDbContext db, Guid processoId, int pessoas, Guid? jaInscrita)
    {
        InscricaoRecord[] inscricoes = [.. Enumerable.Range(0, pessoas).Select(_ => ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(processoId, InicioDoEnvio))];
        db.Set<InscricaoRecord>().AddRange(inscricoes);
        await db.SaveChangesAsync();
        if (jaInscrita is { } gravada)
        {
            inscricoes = [.. inscricoes, await db.Set<InscricaoRecord>().SingleAsync(inscricao => inscricao.Id == gravada)];
        }

        return inscricoes;
    }

    /// <summary>A pessoa enviou, para a convocação, o formulário que a fase exige.</summary>
    internal async Task EnviarAsync(ConvocadoDeTeste convocado)
    {
        db.PreenchimentosDoFormulario.Add(Enviado(convocado));
        await db.SaveChangesAsync();
    }

    private PreenchimentoDoFormularioRecord Enviado(ConvocadoDeTeste convocado) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = convocado.InscricaoId,
        FormularioCodigo = FormulariosDoProcessoDeTeste.Habilitacao,
        FaseChave = FaseDaChamada,
        VersaoConfiguracaoId = chamada.VersaoConfiguracaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        ConvocacaoId = convocado.ConvocacaoId,
        ModalidadeCodigo = modalidade,
        ModalidadeNome = $"Modalidade {modalidade}",
        Situacao = SituacaoDoPreenchimento.Enviado,
        EnviadoEm = InicioDoEnvio,
        CreatedAt = InicioDoEnvio,
    };

    /// <summary>A convocação vai à banca, que ainda não a avaliou.</summary>
    internal async Task<AvaliacaoDaConvocacao> EncaminharAsync(ConvocadoDeTeste convocado, Guid bancaId)
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(chamada.Id, NumeroDaChamada.Criar(chamada.Numero).Value!, chamada.ProcessoSeletivoId, chamada.VersaoConfiguracaoId),
            new(convocado.ConvocacaoId, convocado.InscricaoId, modalidade), bancaId, bancaId, FimDoEnvio);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        db.AddRange(encaminhamento, avaliacao);
        await db.SaveChangesAsync();
        return avaliacao;
    }
}
