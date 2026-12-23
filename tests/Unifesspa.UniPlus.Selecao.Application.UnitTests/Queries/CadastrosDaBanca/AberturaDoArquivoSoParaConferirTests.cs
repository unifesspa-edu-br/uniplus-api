namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Com as três etapas ligadas à pré-análise, só a análise documental abre a foto, o laudo e o exame de outras etapas, e só com a permissão
/// concedida.
/// </summary>
public sealed class AberturaDoArquivoSoParaConferirTests
{
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact(DisplayName = "A análise documental abre a foto, o laudo e o exame, com um registro para cada arquivo")]
    public async Task AnaliseDocumental_AbreComUmRegistroPorArquivo()
    {
        Documentos documentos = Preparar(TipoDeBanca.AnaliseDocumental, DeQuemAvalia);

        foreach (Guid arquivo in new[] { documentos.Foto, documentos.Laudo, documentos.Exame })
        {
            (await documentos.AbrirAsync(arquivo)).IsSuccess.Should().BeTrue();
            await documentos.Cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.DocumentoDaInscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == arquivo), false, Arg.Any<CancellationToken>());
        }
    }

    [Fact(DisplayName = "A heteroidentificação abre a foto da etapa dela e recebe a recusa do inexistente no laudo e no exame, sem registro")]
    public async Task Heteroidentificacao_NaoAbreOLaudoNemOExame()
    {
        Documentos documentos = Preparar(TipoDeBanca.Heteroidentificacao, DeQuemAvalia);

        await ConferirRecusaSemRegistroAsync(documentos, documentos.Laudo, AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        await ConferirRecusaSemRegistroAsync(documentos, documentos.Exame, AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        (await documentos.AbrirAsync(documentos.Foto)).IsSuccess.Should().BeTrue();
        (await documentos.AbrirCadastroAsync()).Itens.Should().ContainSingle().Which.SoParaConferir.Should().BeFalse();
    }

    [Theory(DisplayName = "Sem a concessão de avaliar ou a de consultar a avaliação, a análise documental não abre laudo nem exame, sem registro")]
    [InlineData(PermissaoSelecao.AvaliacoesAvaliar)]
    [InlineData(PermissaoSelecao.AvaliacoesConsultar)]
    public async Task AnaliseDocumental_SemConcessao_NaoAbre(PermissaoSelecao unicaConcedida)
    {
        Documentos documentos = Preparar(TipoDeBanca.AnaliseDocumental, unicaConcedida);

        // Quem não avalia não chega ao cadastro; quem só não pode consultar a avaliação recebe a resposta do cadastro inexistente.
        DomainError esperado = unicaConcedida == PermissaoSelecao.AvaliacoesAvaliar
            ? AvaliacaoDaConvocacaoErrors.NaoEncontrada()
            : AcessoAoProcesso.NaoEncontrado();
        await ConferirRecusaSemRegistroAsync(documentos, documentos.Laudo, esperado);
        await ConferirRecusaSemRegistroAsync(documentos, documentos.Exame, esperado);

        documentos.Cenario.Documentos.Repositorio.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem saber se a pessoa passa pela etapa, o laudo e o exame aparecem sem acesso, e a abertura recebe a recusa do inexistente")]
    public async Task AnaliseDocumental_PublicoIndefinido_MostraSemAcessoENaoAbre()
    {
        Documentos documentos = Preparar(TipoDeBanca.AnaliseDocumental,
            new CenarioDaConsultaDosCadastros(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA"), DeQuemAvalia));

        IReadOnlyList<ItemDoCadastroDto> itens = (await documentos.AbrirCadastroAsync()).Itens;

        itens.Should().HaveCount(3).And.OnlyContain(static item =>
            item.SoParaConferir && item.Situacao.Codigo == "ENTREGUE_SEM_ACESSO" && item.Arquivos == null && item.Envio == null);
        (await documentos.AbrirAsync(documentos.Laudo)).Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        (await documentos.AbrirAsync(documentos.Exame)).Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        documentos.Cenario.Armazenamento.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O laudo sensível sem base legal não entra em configuração nenhuma: a exigência não se cria nem se lê de volta")]
    public void LaudoSemBaseLegal_NaoSeCria()
    {
        DocumentoExigidoDeTeste semBaseLegal = DocumentoExigidoDeTeste.Novo()
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Sensivel) with { HipoteseLegal = " " });

        FluentActions.Invoking(semBaseLegal.Criar).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => semBaseLegal.Reidratar(Guid.CreateVersion7())).Should().Throw<ArgumentException>();
    }

    private static async Task ConferirRecusaSemRegistroAsync(Documentos documentos, Guid arquivo, DomainError esperado)
    {
        Result<AcessoArquivoDoCandidatoDto> resultado = await documentos.AbrirAsync(arquivo);

        resultado.Error.Should().Be(esperado);
        documentos.Cenario.Armazenamento.ReceivedCalls().Should().BeEmpty();
        await documentos.Cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    private static Documentos Preparar(TipoDeBanca banca, params PermissaoSelecao[] concedidas) =>
        Preparar(banca, new CenarioDaConsultaDosCadastros(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 5, tipo: banca), concedidas));

    /// <summary>O cadastro da banca informada, com a foto da heteroidentificação e o laudo e o exame da biopsicossocial já entregues.</summary>
    private static Documentos Preparar(TipoDeBanca banca, CenarioDaConsultaDosCadastros cenario)
    {
        cenario.Armazenamento.GerarUrlLeituraAsync(default!, default!, default, default).ReturnsForAnyArgs("https://armazenamento.exemplo/leitura");
        EtapaProcesso preAnalise = EtapasComPreAnaliseDeTeste.PreAnalise(2);
        EtapasComPreAnaliseDeTeste.LigarAPreAnalise(cenario.Etapa, preAnalise);
        EtapaProcesso daFoto = banca == TipoDeBanca.Heteroidentificacao
            ? cenario.Etapa : EtapasComPreAnaliseDeTeste.ComBanca(TipoDeBanca.Heteroidentificacao, 3, preAnalise);
        EtapaProcesso daSaude = EtapasComPreAnaliseDeTeste.ComBanca(TipoDeBanca.AvaliacaoBiopsicossocial, 4, preAnalise);
        cenario.OutrasEtapas.AddRange(new[] { preAnalise, daFoto, daSaude }.Where(etapa => etapa != cenario.Etapa));
        cenario.Exigencias.AddRange([Exigir(daFoto, "FOTO", "Fotografia"), Exigir(daSaude, "LAUDO", "Laudo médico"), Exigir(daSaude, "EXAME", "Exame")]);
        CadastroRecebido cadastro = cenario.Receber(cenario.Publicar(), cenario.Designacao);
        return new(cenario, cadastro.Avaliacao.Id, [.. cenario.Exigencias.Select(regra => Entregar(cenario, regra))]);
    }

    private static RegraDeComprovacao Exigir(EtapaProcesso etapa, string codigo, string nome) => RegraDeComprovacao.CriarRegraDeDocumento(
        DocumentoExigidoDeTeste.Novo().NaEtapa(etapa.Id).ComTipo(codigo, nome, "SAUDE")
            .ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Sensivel)).Criar().Value!, 0).Value!;

    private static Guid Entregar(CenarioDaConsultaDosCadastros cenario, RegraDeComprovacao regra) =>
        cenario.Documentos.Entregar(cenario.EnvioDaInscricao, regra.DocumentoExigido!, membro: null).Single().Id;

    private sealed record Documentos(CenarioDaConsultaDosCadastros Cenario, Guid CadastroId, Guid[] Arquivos)
    {
        internal Guid Foto => Arquivos[0];
        internal Guid Laudo => Arquivos[1];
        internal Guid Exame => Arquivos[2];

        internal Task<Result<AcessoArquivoDoCandidatoDto>> AbrirAsync(Guid arquivo) => Cenario.AbrirArquivoAsync(CadastroId, arquivo);

        internal async Task<CadastroAbertoDto> AbrirCadastroAsync() => (await Cenario.AbrirAsync(CadastroId)).Value!;
    }
}
