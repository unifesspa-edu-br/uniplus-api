namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Uma pessoa convocada por uma chamada publicada, com o cadastro dela na banca do cenário. O formulário da fase da chamada é o que a banca de
/// pré-análise confere.
/// </summary>
internal sealed record ConvocadoDaPreAnaliseDeTeste(Guid Cadastro, ConvocacaoDaChamada Convocacao, Guid VersaoId)
{
    private const string Fase = "fase";
    private const string Modalidade = "AC";
    private const string NomeDaModalidade = "Ampla concorrência";

    /// <summary>Publica a chamada, com o prazo de envio até amanhã ou, encerrado, até ontem, e encaminha a convocação à banca.</summary>
    /// <param name="numero">O número da chamada; cada convocação do mesmo cenário precisa de um diferente.</param>
    internal static async Task<ConvocadoDaPreAnaliseDeTeste> ConvocarAsync(
        CenarioDeCadastrosDaBanca cenario, bool prazoEncerrado = false, int numero = 1)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = cenario.Designacoes;
        ConvocacaoDaChamada semChamada = await EncaminhamentosDeTeste.ConvocarAsync(designacoes);
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(
            designacoes.Contexto, Publicar(cenario, prazoEncerrado, numero), Grupo, [semChamada.InscricaoId]);
        ConvocacaoDaChamada convocacao = semChamada with { Id = convocacoes[0] };
        return await EncaminharAsync(cenario, convocacao);
    }

    /// <summary>Encaminha à banca do cenário uma convocação da versão que ele publicou.</summary>
    internal static async Task<ConvocadoDaPreAnaliseDeTeste> EncaminharAsync(CenarioDeCadastrosDaBanca cenario, ConvocacaoDaChamada convocacao)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = cenario.Designacoes;
        // A banca lê o período de envio pela chamada da convocação.
        Guid chamada = await designacoes.Contexto.Set<Convocacao>().AsNoTracking()
            .Where(gravada => gravada.Id == convocacao.Id).Select(static gravada => gravada.ChamadaId).SingleAsync();
        await EncaminhamentosDeTeste.IncluirDaChamadaAsync(designacoes, designacoes.VersaoId, chamada, convocacao, cenario.Banca.BancaId);
        await designacoes.Contexto.SaveChangesAsync();
        Guid encaminhamento = designacoes.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.ConvocacaoId == convocacao.Id).Id;
        return new(designacoes.Contexto.AvaliacoesDaConvocacao.Local.Single(a => a.EncaminhamentoId == encaminhamento).Id, convocacao, designacoes.VersaoId);
    }

    /// <summary>Grava, no contexto informado, o preenchimento enviado pela pessoa convocada.</summary>
    internal async Task<Guid> EnviarAsync(UniPlusDbContext contexto, MotivoDoPreenchimento motivo = MotivoDoPreenchimento.Formulario)
    {
        PreenchimentoDoFormularioRecord envio = Preenchimento(motivo);
        contexto.Add(envio);
        await contexto.SaveChangesAsync();
        return envio.Id;
    }

    private PreenchimentoDoFormularioRecord Preenchimento(MotivoDoPreenchimento motivo) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = Convocacao.InscricaoId,
        FormularioCodigo = FormularioDeTeste.CodigoDaInscricao,
        FaseChave = Fase,
        VersaoConfiguracaoId = VersaoId,
        Motivo = motivo,
        ConvocacaoId = Convocacao.Id,
        ModalidadeCodigo = Modalidade,
        ModalidadeNome = NomeDaModalidade,
        Situacao = SituacaoDoPreenchimento.Enviado,
        EnviadoEm = DateTimeOffset.UtcNow,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static Chamada Publicar(CenarioDeCadastrosDaBanca cenario, bool prazoEncerrado, int numero)
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        return Chamada.Criar(cenario.ProcessoId, ChaveLocal.Criar(Fase).Value!, cenario.Designacoes.VersaoId, numero,
            agora.AddDays(-9), agora.AddDays(prazoEncerrado ? -1 : 1), agora.AddDays(-10)).Value!;
    }

    private static GrupoDeVagasDeOrigem Grupo() =>
        new(Guid.CreateVersion7(), OfertaCursoDeTeste.Medicina, new ModalidadeDaConvocacao(Modalidade, NomeDaModalidade));
}
