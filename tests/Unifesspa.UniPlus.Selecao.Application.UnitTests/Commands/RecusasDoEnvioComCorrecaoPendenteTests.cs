namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;

public sealed class RecusasDoEnvioComCorrecaoPendenteTests
{
    [Fact]
    public async Task Conferir_CorrecaoComDocumentoEItemAusentes_ReuneRecusasNaOrdem()
    {
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, MontarVersaoComItemObrigatorioETermo(exigencias: Exigencia));
        Inscricao inscricao = ComoEnviada(cenario.Inscricao);
        ICorrecaoPendenteRepository repositorio = Substitute.For<ICorrecaoPendenteRepository>();
        CorrecoesDaInscricao correcoes = new(inscricao.Id, new Dictionary<string, Guid> { ["INSCRICAO"] = Guid.NewGuid() }, []);
        correcoes.DoFormulario("INSCRICAO", inscricao.Formulario);
        repositorio.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        InscricaoRequest pedido = cenario.Pedido with { Respostas = cenario.Pedido.Respostas!.Where(static r => r.Key != "APELIDO").ToDictionary(static r => r.Key, static r => r.Value) };
        Result<EnvioPreparado> preparado = await PrepararAsync(cenario, inscricao, repositorio, pedido);
        preparado.IsSuccess.Should().BeTrue(preparado.Error?.Message);
        Result<EnvioConferido> resultado = await Conferencia(cenario, repositorio).ConferirAsync(preparado.Value!, CancellationToken.None);
        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(InscricaoErrorCodes.DocumentoObrigatorioAusente, InscricaoErrorCodes.ItemObrigatorioAusente);
    }

    private static Inscricao ComoEnviada(Inscricao inscricao) => Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId,
        inscricao.Titular, EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "00000001", null), inscricao.Formulario,
        inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));

    private static Task<Result<EnvioPreparado>> PrepararAsync(CenarioDoEnvioDeTeste cenario, Inscricao inscricao, ICorrecaoPendenteRepository repositorio, InscricaoRequest pedido) =>
        new PreparacaoDoEnvioDaInscricao(new PeriodoDaInscricaoResolver(cenario.Processos, cenario.Codecs, DivulgacaoDeTeste.Fuso()),
            new VersaoDaInscricaoResolver(cenario.Processos, cenario.Codecs), new ContextoDaVersaoFixadaResolver(cenario.Processos, cenario.Codecs), DivulgacaoDeTeste.Relogio, repositorio)
            .PrepararAsync(inscricao, new SubmeterInscricaoCommand(ProcessoId, pedido, PrecondicaoIfMatch.DeTags([inscricao.ETag])), CancellationToken.None);

    private static ConferenciaDoEnvioDaInscricao Conferencia(CenarioDoEnvioDeTeste cenario, ICorrecaoPendenteRepository correcoes)
    {
        IConferenciaEnderecoGeo geo = SubmeterDeTeste.ConferenciaQueAceitaTudo();
        IResolvedorFusoInstitucional fuso = DivulgacaoDeTeste.Fuso();
        DocumentosEnviadosDaInscricao documentos = new(Substitute.For<IDocumentoDaInscricaoRepository>(), correcoes,
            new PermissaoParaAlterarArquivosResolver(cenario.Processos, cenario.Codecs, new PeriodoDaInscricaoResolver(cenario.Processos, cenario.Codecs, fuso), fuso));
        return new(new ConferenciaDasRespostasDoEnvio(new ConferenciaDoEnderecoDaInscricao(geo), new ConferenciaDosMunicipiosDaInscricao(geo)), documentos, fuso, SubmeterDeTeste.UsuarioComCpf(cenario.Cpf));
    }

    private static (IReadOnlyList<DocumentoExigido>, IReadOnlyList<RegraDeComprovacao>) Exigencia(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.First(static f => f.ColetaInscricao).Id;
        DocumentoExigido documento = DocumentoExigidoDeTeste.Novo().NaFase(fase).ComTipo("LAUDO", "Laudo", "CAT")
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao).Criar().Value!;
        return ([documento], [RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]);
    }
}
