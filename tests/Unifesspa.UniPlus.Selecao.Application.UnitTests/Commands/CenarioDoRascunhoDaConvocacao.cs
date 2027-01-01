namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text;
using System.Text.Json;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A candidata convocada que guarda o rascunho do formulário da chamada, com cada porta sob controle do teste. As
/// propriedades mudam o cenário entre uma tentativa e outra.
/// </summary>
internal sealed class CenarioDoRascunhoDaConvocacao
{
    internal const string Formulario = "HABILITACAO";
    internal const string Dado = "PROFISSAO";

    internal static readonly DateTimeOffset Inicio = new(2026, 2, 2, 12, 0, 0, TimeSpan.Zero);
    internal static readonly DateTimeOffset Fim = Inicio.AddDays(8);

    private static readonly Cpf Titular = PersonasDeTeste.FernandaDrumond;

    private readonly Guid _inscricaoId = Guid.CreateVersion7();
    private readonly EnvelopeReidratado _versaoLida;
    private readonly VersaoConfiguracao _versao;
    private readonly List<VersaoConfiguracao> _versoes = [];

    private readonly IConsultasDaInscricaoDoDono _consultas = Substitute.For<IConsultasDaInscricaoDoDono>();
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IRegistroCodecsEnvelope _registro = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IUserContext _usuario = SalvarDeTeste.UsuarioComCpf(Titular);

    /// <param name="versaoLida">A versão que a chamada fixou; sem ela, a do formulário da habilitação sem documentos.</param>
    /// <param name="anteriores">As versões divulgadas antes da que a chamada fixou, da primeira para a última.</param>
    internal CenarioDoRascunhoDaConvocacao(EnvelopeReidratado? versaoLida = null, params IReadOnlyList<EnvelopeReidratado> anteriores)
    {
        _versaoLida = versaoLida ?? EnvelopeDoFormulario();
        _registro.LeAVersao(Arg.Any<string>()).Returns(true);
        _versao = anteriores.Append(_versaoLida).Select(Divulgar).ToList()[^1];
        Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_versoes);
        _convocacoes.DaInscricaoAsync(_inscricaoId, Arg.Any<CancellationToken>()).Returns(_ => [Convocacao()]);
        Consultas.ObterDonoDaUltimaPorProcessoECpfAsync(ProcessoId, Titular, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(_inscricaoId, "conta-1"));
        Consultas.ObterPorIdECpfEContaAsync(_inscricaoId, Titular, "conta-1", Arg.Any<CancellationToken>()).Returns(_ => Inscricao());
        Preenchimentos.ObterConteudoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
                new Dictionary<string, JsonElement>(), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []));
        Preenchimentos.ListarSituacoesAsync(_inscricaoId, Arg.Any<CancellationToken>()).Returns(_ => Situacoes());
        Inscricoes.TentarAvancarRevisaoAsync(_inscricaoId, Revisao, false, Arg.Any<CancellationToken>()).Returns(_ => RevisaoAvanca);
        Comprovantes.ContarComprovantesDasConvocacoesAsync(_inscricaoId, Arg.Any<CancellationToken>()).Returns(_ => Emitidos);
    }

    private VersaoConfiguracao Divulgar(EnvelopeReidratado lida)
    {
        DocumentoCongelado documento = new(Encoding.UTF8.GetBytes("{}"), "0.0.22", "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(Guid.CreateVersion7(), documento, Guid.CreateVersion7(), "user-conta-1", Inicio.AddDays(-30))
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "user-conta-1", Inicio.AddDays(_versoes.Count - 30));
        _registro.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(lida));
        _versoes.Add(versao);
        return versao;
    }

    /// <summary>A versão da posição dada, na ordem da divulgação, passa a não se ler.</summary>
    internal void TornarIlegivel(int posicao) => _registro.Reidratar(_versoes[posicao]).Returns(
        Result<EnvelopeReidratado>.Failure(new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, "Chave ausente.")));

    internal const int Revisao = 4;

    /// <summary>A primeira versão divulgada do processo; sem versões anteriores, é a que a chamada fixou.</summary>
    internal Guid PrimeiraVersaoId => _versoes[0].Id;

    internal static EnvelopeReidratado EnvelopeDoFormulario(bool obrigatorio = true) =>
        FormularioDaInscricaoDeTeste.EnvelopeCom(new FormularioDaInscricaoDeTeste(Formulario, obrigatorio, [Dado], []));

    internal Guid InscricaoId => _inscricaoId;

    internal IUserContext Usuario => _usuario;

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();

    internal IInscricaoRepository Inscricoes { get; } = Substitute.For<IInscricaoRepository>();

    internal IPreenchimentoDaConvocacaoRepository Preenchimentos { get; } = Substitute.For<IPreenchimentoDaConvocacaoRepository>();

    internal IConfirmacaoDoEmailDaBancaRepository Confirmacoes { get; } = Substitute.For<IConfirmacaoDoEmailDaBancaRepository>();

    /// <summary>As respostas guardadas sobre o vínculo; nenhuma, se o teste não diz.</summary>
    internal IConsultasDeVinculoRepository Vinculos { get; } = Substitute.For<IConsultasDeVinculoRepository>();

    internal IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();

    internal IComprovanteDaInscricaoRepository Comprovantes { get; } = Substitute.For<IComprovanteDaInscricaoRepository>();

    /// <summary>Quantos comprovantes cada formulário emitiu em cada convocação; nenhum, se o teste não diz.</summary>
    internal IReadOnlyList<ComprovantesDoFormularioNaConvocacao> Emitidos { get; set; } = [];

    internal IConsultasDaInscricaoDoDono Consultas => _consultas;

    internal Guid ProcessoId => _versao.ProcessoSeletivoId;

    internal Guid ConvocacaoId { get; } = Guid.CreateVersion7();

    /// <summary>A oferta pela qual a candidata foi convocada, como a versão lida a descreve.</summary>
    internal OfertaDeCursoCertameDto Oferta => ContextoDaVersaoFixadaResolver.OfertasDaVersao(_versaoLida.Configuracao)[0];

    /// <summary>Troca a oferta da convocação por uma dada; sem troca, é a primeira da versão.</summary>
    internal Guid? OfertaConvocada { get; set; }

    internal SituacaoInscricao Situacao { get; set; } = SituacaoInscricao.Enviada;

    /// <summary>O que a candidata enviou na inscrição, com o que se calculou naquele envio; sem respostas, se o teste não diz.</summary>
    internal FormularioDaInscricao EnviadoNaInscricao { get; set; } = Gravado([]);

    internal bool JaEnviado { get; set; }

    /// <summary>Se quem já enviou o formulário foi esta convocação, e não outra.</summary>
    internal bool EnviadoNesta { get; set; }

    /// <summary>O instante do primeiro envio do formulário, por esta convocação ou por outra.</summary>
    internal DateTimeOffset EnviadoEm { get; set; } = Inicio;

    internal bool RevisaoAvanca { get; set; } = true;

    internal DateTimeOffset Agora { get; set; } = Inicio.AddDays(1);

    internal IResolvedorFusoInstitucional Fuso { get; } = DivulgacaoDeTeste.Fuso();

    internal Guid ConvocacaoPedida { get; set; }

    internal string FormularioPedido { get; set; } = Formulario;

    internal PrecondicaoIfMatch Precondicao { get; set; } = PrecondicaoIfMatch.Ausente;

    internal RascunhoDaConvocacaoRequest Recebido { get; set; } = new();

    internal PrecondicaoIfMatch PrecondicaoAtual =>
        PrecondicaoIfMatch.DeTags([new RevisaoDoPreenchimentoDaConvocacao(_inscricaoId, Revisao, ConvocacaoId, Formulario).ETag]);

    internal static Dictionary<string, JsonElement> Resposta(string dado, object? valor) =>
        new(StringComparer.Ordinal) { [dado] = JsonSerializer.SerializeToElement(valor) };

    /// <summary>O que a inscrição enviada guarda, com o que se calculou no envio dela e as datas de referência dos cálculos.</summary>
    internal static FormularioDaInscricao Gravado(
        Dictionary<string, JsonElement> respostas, Dictionary<string, JsonElement>? calculados = null, Dictionary<string, DateOnly>? datas = null,
        Guid? versaoFixada = null) =>
        FormularioDaInscricao.Reidratar(versaoFixada ?? Guid.CreateVersion7(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas,
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            calculados ?? [], new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio, datas);

    /// <summary>Os códigos das recusas do pedido inteiro, na ordem em que saem.</summary>
    internal async Task<IReadOnlyList<string>> RecusasAsync()
    {
        Result<FormularioDaConvocacaoDto> salvo = await SalvarComRespostaAsync();
        return [.. salvo.Errors.Select(static e => e.Error.Code)];
    }

    internal Task<Result<FormularioDaConvocacaoDto>> SalvarComRespostaAsync() => SalvarRascunhoDaConvocacaoCommandHandler.Handle(
        new(ProcessoId, new(ConvocacaoPedida, FormularioPedido), Recebido, Precondicao),
        Processos, Acesso(), Salvamento(), Leitura(), _usuario, CancellationToken.None);

    /// <summary>A gravação sem a leitura de volta, que depende do documento publicado.</summary>
    internal async Task<Result<FormularioDeUmaConvocacao>> SalvarAsync()
    {
        Result<FormularioDeUmaConvocacao> pedido = await Acesso().ObterFormularioAsync(
            ProcessoId, new(ConvocacaoPedida, FormularioPedido), _usuario, CancellationToken.None);
        return await Salvamento().SalvarAsync(pedido.Value!, Recebido, Precondicao, _usuario, CancellationToken.None);
    }

    /// <summary>O formulário da chamada aberto pela candidata, com o que está guardado.</summary>
    internal Task<Result<FormularioDaConvocacaoDto>> AbrirAsync() => ObterFormularioDaConvocacaoQueryHandler.Handle(
        new(ProcessoId, ConvocacaoId, Formulario), Acesso(), Leitura(), _usuario, CancellationToken.None);

    /// <summary>Os documentos que o corpo recebido pede, consultados sem guardar.</summary>
    internal async Task<Result<DocumentosDaInscricaoDto>> AvaliarNaTelaAsync() =>
        await new PreviaDoFormularioDaConvocacao(Preenchimentos, Substitute.For<IEnderecoNoAcervoPublico>(), SemArquivos(), Avaliacao())
            .AvaliarAsync(await FormularioDaChamadaAsync(), new(Recebido.Respostas, Recebido.Grupos), CancellationToken.None);

    private async Task<FormularioDeUmaConvocacao> FormularioDaChamadaAsync() => (await Acesso().ObterFormularioAsync(
        ProcessoId, new(ConvocacaoId, Formulario), _usuario, CancellationToken.None)).Value!;

    internal AberturaDoFormularioDaConvocacao Abertura() =>
        new(Preenchimentos, _registro, Substitute.For<IEnderecoNoAcervoPublico>(), SemArquivos(), Comprovantes, Avaliacao(), new(Entregues(), new(Avaliacoes)));

    internal LeituraDaConfirmacaoDoEmail Leitura() => new(
        Confirmacoes, Preenchimentos, Abertura(), Options.Create(new ConfirmacaoDoEmailDaBancaOptions()), new RelogioFixo(Agora));

    internal Task<Result<IReadOnlyList<ConvocacaoDaInscricaoDto>>> ListarAsync() => ListarConvocacoesDaInscricaoQueryHandler.Handle(
        new(ProcessoId), Acesso(), Resumos(SemCorrecoes(), Substitute.For<IDocumentoDaInscricaoRepository>()), _usuario,
        new RelogioDoEnvio(new RelogioFixo(Agora), DivulgacaoDeTeste.Fuso()), CancellationToken.None);

    /// <summary>Os resumos da lista, com as correções e os documentos dados.</summary>
    internal ResumosDasConvocacoes Resumos(ICorrecaoPendenteRepository correcoes, IDocumentoDaInscricaoRepository documentos) => new(
        Preenchimentos, Comprovantes, correcoes,
        new(documentos, correcoes, new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()),
        new(Entregues(), new(Avaliacoes)));

    /// <summary>O que as pré-análises entregaram à pessoa; sem conclusão registrada, nada.</summary>
    internal PedidosEntreguesDaConvocacao Entregues() => new(Avaliacoes, Comprovantes, new(Preenchimentos, Cifrador));

    internal ICifradorDoParecer Cifrador { get; } = Substitute.For<ICifradorDoParecer>();

    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();

    internal AcessoAConvocacao Acesso() =>
        new(new InscricaoAtivaDoCandidato(new InscricaoDoDono(Consultas, _usuario)), _convocacoes, Processos, _registro, Vinculos);

    internal AvaliacaoDoFormularioDaConvocacao Avaliacao() => new(Preenchimentos, new DatasDeReferenciaDasVersoesDivulgadas(Processos, _registro));

    private SalvamentoDoRascunhoDaConvocacao Salvamento() => new(
        new ConferenciaDoRascunhoDaConvocacao(new AberturaDoPreenchimentoDaConvocacao(Preenchimentos, new RelogioDoEnvio(new RelogioFixo(Agora), DivulgacaoDeTeste.Fuso())),
            Avaliacao(), new ConferenciaDoEnderecoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>())),
        Inscricoes, Preenchimentos, UnidadeDeTrabalho);

    private ICorrecaoPendenteRepository SemCorrecoes()
    {
        ICorrecaoPendenteRepository correcoes = Substitute.For<ICorrecaoPendenteRepository>();
        correcoes.ObterDaConvocacaoAsync(_inscricaoId, ConvocacaoId, Arg.Any<CancellationToken>())
            .Returns(_ => new CorrecoesDaInscricao(_inscricaoId, new Dictionary<string, Guid>(), []));
        return correcoes;
    }

    private ArquivosDoFormularioDaConvocacao SemArquivos()
    {
        ICorrecaoPendenteRepository correcoes = SemCorrecoes();
        DocumentosEnviadosDaInscricao enviados = new(Substitute.For<IDocumentoDaInscricaoRepository>(), correcoes,
            new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao());
        return new(enviados, Preenchimentos, correcoes, new RelogioDoEnvio(new RelogioFixo(Agora), Fuso));
    }

    private Inscricao Inscricao() => Domain.Entities.Inscricao.Reidratar(
        _inscricaoId, ProcessoId, TitularDaInscricao.Reidratar(Titular, "conta-1", "https://issuer"),
        EstadoDaInscricao.Reidratar(Situacao, "000123", null), EnviadoNaInscricao, Revisao, new DatasDeGravacaoDaInscricao(Inicio.AddDays(-20), null));

    private ConvocacaoView Convocacao()
    {
        FormularioProcesso formulario = _versaoLida.Configuracao.Coleta.Formularios[0];
        string fase = _versaoLida.Configuracao.Cronograma.CronogramaFases.Single(f => f.Id == formulario.FaseId).Chave.Valor;
        return new ConvocacaoView(ConvocacaoId, Guid.CreateVersion7(), _inscricaoId, 1, ProcessoId, fase, _versao.Id,
            new PeriodoDeEnvioView(Inicio, Fim), new GrupoDeVagasDeOrigemView(OfertaConvocada ?? Oferta.OfertaCursoOrigemId, "LB_EP", "Baixa renda e escola pública"));
    }

    private IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> Situacoes() =>
        JaEnviado || EnviadoNesta ? [new(EnviadoNesta ? ConvocacaoId : Guid.CreateVersion7(), Formulario, SituacaoDoPreenchimento.Enviado, EnviadoEm)] : [];
}
