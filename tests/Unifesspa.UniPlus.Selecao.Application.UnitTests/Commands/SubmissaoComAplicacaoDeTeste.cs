namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;

internal sealed class SubmissaoComAplicacaoDeTeste(
    IInscricaoRepository inscricoes, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs,
    IUnitOfWork unitOfWork, IUserContext usuario)
{
    public required IConsultasDaInscricaoDoDono Consultas { get; init; }
    public IConferenciaEnderecoGeo Geo { get; init; } = SubmeterDeTeste.ConferenciaQueAceitaTudo();
    public IGeradorDeNumeroInscricao Numeros { get; init; } = SubmeterDeTeste.GeradorQueDevolve("00000001");
    public TimeProvider Relogio { get; init; } = DivulgacaoDeTeste.Relogio;
    public IDocumentoDaInscricaoRepository Documentos { get; init; } = Substitute.For<IDocumentoDaInscricaoRepository>();
    public ICorrecaoPendenteRepository Correcoes { get; init; } = Substitute.For<ICorrecaoPendenteRepository>();

    public required IAplicacaoDaCorrecaoNoEnvio Aplicacao { get; init; }

    public IHistoricoDosDocumentosNoEnvio HistoricoDosDocumentos { get; init; } = Substitute.For<IHistoricoDosDocumentosNoEnvio>();

    public Task<Result<ReciboDaInscricaoDto>> SubmeterAsync(SubmeterInscricaoCommand command) =>
        SubmeterInscricaoCommandHandler.Handle(command, processos, new InscricaoDoDono(Consultas, usuario), CriarSubmissao(), unitOfWork, CancellationToken.None);

    private SubmissaoDaInscricao CriarSubmissao()
    {
        ICertameDivulgadoRepository certames = DivulgacaoDeTeste.Certame(ProcessoId);
        IResolvedorFusoInstitucional fuso = DivulgacaoDeTeste.Fuso();
        DocumentosEnviadosDaInscricao enviados = new(Documentos, Correcoes,
            new PermissaoParaAlterarArquivosResolver(processos, codecs, new PeriodoDaInscricaoResolver(processos, codecs, fuso), fuso));
        return new SubmissaoDaInscricao(
            new PreparacaoDoEnvioDaInscricao(new PeriodoDaInscricaoResolver(processos, codecs, fuso),
                new VersaoDaInscricaoResolver(processos, codecs), new ContextoDaVersaoFixadaResolver(processos, codecs), Relogio, Correcoes),
            new ConferenciaDoEnvioDaInscricao(new ConferenciaDasRespostasDoEnvio(new ConferenciaDoEnderecoDaInscricao(Geo), new ConferenciaDosMunicipiosDaInscricao(Geo)), enviados, fuso, usuario),
            new RegistroDoEnvioDaInscricao(inscricoes, SubmeterDeTeste.ComprovantesDe(inscricoes), Numeros, new ApuracaoDaConclusaoNoEnvio(Substitute.For<IEnviosDeFormulario>(), Substitute.For<IConclusoesDeFase>()), Aplicacao, HistoricoDosDocumentos));
    }
}
