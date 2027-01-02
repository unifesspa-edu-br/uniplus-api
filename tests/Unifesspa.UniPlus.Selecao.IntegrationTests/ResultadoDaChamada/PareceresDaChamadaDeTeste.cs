namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;

/// <summary>
/// Os pareceres de uma pessoa designada para a banca, que não aceita o documento fictício de cada convocado, gravados com a cifra do host.
/// </summary>
internal sealed class PareceresDaChamadaDeTeste(
    UniPlusDbContext db, ICifradorDoParecer cifrador, ConvocadosDaChamadaDeTeste convocados, DesignacaoNaBanca avaliadora, Guid motivoId)
{
    internal const string ContaDaAvaliadora = "conta-da-avaliadora-de-teste";
    internal const string TextoDoParecer = "A assinatura não confere com a do documento.";
    internal const string DescricaoDoMotivo = "O documento não atende ao edital";
    internal const string TextoFinalDaVotacao = "A banca concluiu que o documento não atende ao edital.";
    internal const string TextoDoPrimeiroVoto = "A documentação apresentada não atende ao requisito.";
    internal const string TextoDoSegundoVoto = "O requisito do edital não foi comprovado.";
    internal const string MarcacaoDoPrimeiroVoto = "marcacao_ficticia_primeiro_voto";
    internal const string MarcacaoDoSegundoVoto = "marcacao_ficticia_segundo_voto";
    internal const string ContaDaPresidencia = "conta-da-presidencia-de-teste";
    internal const string NomeDaPresidencia = "Presidência de teste";

    internal Guid MotivoId => motivoId;

    internal static async Task<PareceresDaChamadaDeTeste> CriarAsync(
        UniPlusDbContext db, ICifradorDoParecer cifrador, ConvocadosDaChamadaDeTeste convocados, BancaRequerida banca, Guid tipoFaseOrigemId,
        string? nomeDaAvaliadora = null, string? descricaoDoMotivo = null)
    {
        Chamada chamada = convocados.Chamada;
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(db, chamada.ProcessoSeletivoId, $"{chamada.Numero}", banca.Id);
        PessoaDaBanca pessoa = new("emissor", $"{ContaDaAvaliadora}-{chamada.Numero}", nomeDaAvaliadora);
        await PortariasNoBancoDeTeste.IncluirAsync(db, portaria.Id, pessoa);
        DesignacaoNaBanca avaliadora = DesignacaoNaBanca.Criar(banca.Id, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, InicioDoEnvio);
        avaliadora.Designar(portaria.Id, chamada.VersaoConfiguracaoId, pessoa, InicioDoEnvio);
        db.Add(avaliadora);
        await db.SaveChangesAsync();
        return new(db, cifrador, convocados, avaliadora, await EscolherMotivoAsync(db, chamada.ProcessoSeletivoId, tipoFaseOrigemId, descricaoDoMotivo));
    }

    /// <summary>A pessoa vai à banca, que indefere porque não aceita o documento dela.</summary>
    internal async Task IndeferirAsync(ConvocadoDeTeste convocado, string itemDoEdital, DocumentoExigido? exigencia = null) =>
        await ConcluirIndeferindoAsync(db, cifrador, await convocados.EncaminharAsync(convocado, avaliadora.BancaId), convocado, itemDoEdital, exigencia);

    internal async Task<string[]> IndeferirPorVotacaoAsync(ConvocadoDeTeste convocado, string itemDoEdital)
    {
        AvaliacaoDaConvocacao avaliacao = await convocados.EncaminharAsync(convocado, avaliadora.BancaId);
        DesignacaoNaBanca presidencia = CriarPresidencia();
        await PortariasNoBancoDeTeste.IncluirAsync(db, avaliadora.PortariaId!.Value, presidencia.Pessoa);
        db.Add(presidencia);
        await ComprovanteDeTeste.InserirAsync(db, [convocado.InscricaoId]);
        Guid comprovante = await db.Database.SqlQuery<Guid>(
            $"SELECT id AS \"Value\" FROM selecao.comprovantes_inscricao WHERE inscricao_id = {convocado.InscricaoId}").SingleAsync();
        await RegistrarVotacaoAsync(avaliacao, presidencia, comprovante, itemDoEdital);
        await db.SaveChangesAsync();
        return [avaliadora.Id.ToString(), presidencia.Id.ToString()];
    }

    private DesignacaoNaBanca CriarPresidencia()
    {
        PessoaDaBanca pessoa = new("emissor", ContaDaPresidencia, NomeDaPresidencia);
        DesignacaoNaBanca presidencia = DesignacaoNaBanca.Criar(avaliadora.BancaId, pessoa,
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, InicioDoEnvio);
        presidencia.Designar(avaliadora.PortariaId!.Value, convocados.Chamada.VersaoConfiguracaoId, pessoa, InicioDoEnvio);
        return presidencia;
    }

    private async Task RegistrarVotacaoAsync(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca presidencia, Guid comprovante, string itemDoEdital)
    {
        VotoDaAvaliacao primeiro = await CriarVotoAsync(avaliacao.Id, presidencia, 1, TextoDoPrimeiroVoto, comprovante);
        VotoDaAvaliacao segundo = await CriarVotoAsync(avaliacao.Id, avaliadora, 2, TextoDoSegundoVoto, comprovante);
        VotacaoDaAvaliacao votacao = VotacaoDaAvaliacao.Criar(avaliacao.Id, 1,
            new(new(SentidoDoMotivo.Desfavoravel, 0, 2), FormaDoResultado.Unanimidade),
            [(new(presidencia.Id, presidencia.Id, InicioDoEnvio, FimDoEnvio), true),
             (new(avaliadora.Id, avaliadora.Id, InicioDoEnvio, FimDoEnvio), true)], null, FimDoEnvio);
        await new VotacoesDaAvaliacaoRepository(db, cifrador).AdicionarAsync(new VotoRegistrado([primeiro, segundo], votacao), CancellationToken.None);
        ParecerFinalInformado informado = new(motivoId, TextoFinalDaVotacao, [itemDoEdital]);
        ParecerEmClaro claro = informado.EmClaro([new(motivoId, SentidoDoMotivo.Desfavoravel)], SentidoDoMotivo.Desfavoravel);
        ParecerFinalPreparado preparado = new(claro, await cifrador.CifrarAsync(claro, CancellationToken.None));
        db.Add(avaliacao.ConcluirPelaVotacao(votacao, presidencia, preparado, [comprovante], null, FimDoEnvio));
    }

    private async Task<VotoDaAvaliacao> CriarVotoAsync(Guid avaliacaoId, DesignacaoNaBanca designacao, int numero, string texto, Guid comprovante)
    {
        Guid id = Guid.CreateVersion7();
        string marcacao = numero == 1 ? MarcacaoDoPrimeiroVoto : MarcacaoDoSegundoVoto;
        VotoEmClaro claro = new(new(id, SentidoDoMotivo.Desfavoravel, texto),
            new(id, null, [new(marcacao, RespostaDaConferencia.NaoAtendido)]), [comprovante]);
        VotoPreparado preparado = await cifrador.CifrarAsync(claro, CancellationToken.None);
        return VotoDaAvaliacao.Criar(avaliacaoId, 1, numero,
            new(new(designacao.Id, designacao.Id, designacao.FuncaoNaBanca), 1, SentidoDoMotivo.Desfavoravel, designacao.Pessoa, FimDoEnvio), preparado);
    }

    /// <summary>O cadastro é devolvido e recebe outro parecer, que cita outro item do edital, gravados na sessão de banco informada.</summary>
    internal async Task SubstituirParecerAsync(UniPlusDbContext sessao, ICifradorDoParecer cifradorDaSessao, ConvocadoDeTeste convocado)
    {
        AvaliacaoDaConvocacao avaliacao = await sessao.Set<AvaliacaoDaConvocacao>().SingleAsync(candidata => sessao.Set<EncaminhamentoDaConvocacao>()
            .Any(encaminhamento => encaminhamento.Id == candidata.EncaminhamentoId && encaminhamento.ConvocacaoId == convocado.ConvocacaoId));
        ParecerDaBanca anterior = await sessao.Set<ParecerDaBanca>().SingleAsync(parecer => parecer.Id == avaliacao.ParecerVigenteId);
        sessao.Add(avaliacao.Devolver(Guid.CreateVersion7(), avaliadora.Pessoa, TextoSensivelCifrado.Reidratar([1, 2, 3]), FimDoEnvio.AddSeconds(30)).Value!);
        await sessao.SaveChangesAsync();
        await GravarSubstitutoAsync(sessao, cifradorDaSessao, avaliacao, anterior, convocado);
    }

    private async Task GravarSubstitutoAsync(UniPlusDbContext sessao, ICifradorDoParecer cifradorDaSessao,
        AvaliacaoDaConvocacao avaliacao, ParecerDaBanca anterior, ConvocadoDeTeste convocado)
    {
        Guid comprovante = await ComprovanteAsync(sessao, convocado);
        ParecerConferido conferido = NaoAceitar(avaliacao.Id, "9.9");
        ParecerCifrado cifrado = await cifradorDaSessao.CifrarAsync(
            ParecerEmClaro.De(conferido, [new(conferido.Itens[0].Item.ItemId, comprovante, [new string('a', 64)])], escolhaDaListaId: null), CancellationToken.None);
        sessao.Add(avaliacao.Concluir(avaliadora, conferido, cifrado, [comprovante], anterior, FimDoEnvio.AddMinutes(1)).Value!);
        await sessao.SaveChangesAsync();
    }

    private static Task<Guid> ComprovanteAsync(UniPlusDbContext sessao, ConvocadoDeTeste convocado) => sessao.Database
        .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM selecao.comprovantes_inscricao WHERE inscricao_id = {convocado.InscricaoId}").SingleAsync();

    private async Task ConcluirIndeferindoAsync(UniPlusDbContext sessao, ICifradorDoParecer cifradorDaSessao,
        AvaliacaoDaConvocacao avaliacao, ConvocadoDeTeste convocado, string itemDoEdital, DocumentoExigido? exigencia = null)
    {
        sessao.Add(avaliacao.Assumir(avaliadora, FimDoEnvio).Value!);
        await sessao.SaveChangesAsync();
        await ComprovanteDeTeste.InserirAsync(sessao, [convocado.InscricaoId]);
        Guid comprovante = await ComprovanteAsync(sessao, convocado);
        ParecerConferido conferido = NaoAceitar(avaliacao.Id, itemDoEdital, exigencia);
        ParecerCifrado cifrado = await cifradorDaSessao.CifrarAsync(
            ParecerEmClaro.De(conferido, [new(conferido.Itens[0].Item.ItemId, comprovante, [new string('a', 64)])], escolhaDaListaId: null), CancellationToken.None);
        sessao.Add(avaliacao.Concluir(avaliadora, conferido, cifrado, [comprovante], ultimoParecer: null, FimDoEnvio).Value!);
        await sessao.SaveChangesAsync();
    }

    private ParecerConferido NaoAceitar(Guid avaliacaoId, string itemDoEdital, DocumentoExigido? exigencia = null)
    {
        Guid etapa = exigencia?.ExigidoNaEtapaId ?? Guid.CreateVersion7();
        DocumentoExigido documento = exigencia ?? DocumentoExigidoDeTeste.Novo().NaEtapa(etapa)
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Pessoal)).Criar().Value!;
        ItensDaAnalise analise = ItensDaAnalise.DaEtapa(etapa, avaliacaoId,
            [new(documento.Id, OcorrenciaId: null, etapa, documento.Obrigatorio, Dispensada: false, TemArquivo: true)], Enviado(documento));
        ParecerInformado informado = new(null, null,
            [new(analise.ADecidir[0].ItemId, ResultadoDoItemDoParecer.NaoAceito.Codigo(), motivoId, TextoDoParecer, [itemDoEdital], null, null)], []);
        return ParecerConferido.Conferir(informado, analise, [], [new(motivoId, SentidoDoMotivo.Desfavoravel)], []).Value!;
    }

    private static ComprovacaoDoCadastro Enviado(DocumentoExigido documento) => ComprovacaoDoCadastro.De(
        RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]),
        new AvaliacaoFormulario(new Dictionary<string, DadoResolvido>(StringComparer.Ordinal), [], [], [], []),
        new Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> { [documento.Id] = [new ApresentacaoDocumento(Guid.CreateVersion7())] },
        ExigenciasQueAguardamDados.Nenhuma).Value!;

    // O processo já está publicado: a escolha entra direto no banco, como se fosse da primeira versão.
    private static async Task<Guid> EscolherMotivoAsync(UniPlusDbContext db, Guid processoId, Guid tipoFaseOrigemId, string? descricao)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(),
            $"TESTE_{Guid.NewGuid():N}"[..30].ToUpperInvariant(), descricao ?? DescricaoDoMotivo, null, SentidoDoMotivo.Desfavoravel)).Value!;
        db.MotivosDeDecisao.Add(motivo);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao,
                subclassificacao, sentido, tipo_fase_origem_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {processoId}, id, tipo, codigo, descricao, subclassificacao, sentido, {tipoFaseOrigemId}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo.Id}
            """);
        return motivo.Id;
    }
}
