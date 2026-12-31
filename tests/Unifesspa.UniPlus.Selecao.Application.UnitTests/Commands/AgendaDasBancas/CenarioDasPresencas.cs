namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A presidência, que registra a presença numa sessão que acabou de começar, com dois motivos desfavoráveis e um favorável no edital de
/// teste.
/// </summary>
internal sealed class CenarioDasPresencas
{
    internal static readonly PermissaoSelecao Registrar = PermissaoSelecao.SessoesDaBancaRegistrarPresenca;
    internal static readonly TextoSensivelCifrado Cifrada = TextoSensivelCifrado.Reidratar([9, 9, 9]);
    private readonly ProdutoDaEtapa _resultado = ProdutoDaEtapa.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Definitivo);

    /// <param name="agenda">A agenda, quando o teste já a tem; o acesso e o momento dela ficam como estão.</param>
    internal CenarioDasPresencas(CenarioDaAgendaDeTeste? agenda = null)
    {
        Agenda = agenda ?? DaPresidencia();
        Agenda.Etapa.DefinirProdutos([_resultado]);
        DoEdital = [Motivo("MOTIVO_A", SentidoDoMotivo.Desfavoravel), Motivo("MOTIVO_B", SentidoDoMotivo.Desfavoravel), Motivo("MOTIVO_C", SentidoDoMotivo.Favoravel)];
        Motivos.ListarDaVersaoPublicadaAsync(Agenda.Banca.ProcessoSeletivoId, 1, Arg.Any<CancellationToken>()).Returns(DoEdital);
        Atos.ListarDoProcessoAsync(Agenda.Banca.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([]);
        Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(Cifrada);
    }

    internal CenarioDaAgendaDeTeste Agenda { get; }
    internal IReadOnlyList<MotivoDeDecisaoDoProcesso> DoEdital { get; }
    internal IMotivoDeDecisaoDoProcessoRepository Motivos { get; } = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    internal IAtoDoProcessoRepository Atos { get; } = Substitute.For<IAtoDoProcessoRepository>();
    internal ICifradorDeTextoSensivel Cifrador { get; } = Substitute.For<ICifradorDeTextoSensivel>();
    internal ParametrosDaEntrevistaEmMemoria Parametros { get; } = new([]);
    internal Guid MotivoDaFalta => DoEdital[0].MotivoDeDecisaoOrigemId;
    internal Guid OutroMotivoDaFalta => DoEdital[1].MotivoDeDecisaoOrigemId;
    internal Guid MotivoFavoravel => DoEdital[2].MotivoDeDecisaoOrigemId;

    internal static PresencaInformada Presente(Guid? participacaoId) => new(participacaoId, "PRESENTE", null);

    internal PresencaInformada Falta(Guid? participacaoId) => new(participacaoId, "FALTA", MotivoDaFalta);

    internal Task<Result<SessaoDaBancaGravadaDto>> RegistrarAsync(SessaoAgendada sessao, params PresencaInformada[]? registros) =>
        PedirAsync(sessao, justificativa: null, precondicao: null, registros);

    internal Task<Result<SessaoDaBancaGravadaDto>> CorrigirAsync(SessaoAgendada sessao, params PresencaInformada[] registros) =>
        PedirAsync(sessao, "Registro feito na pessoa errada.", precondicao: null, registros);

    internal Task<Result<SessaoDaBancaGravadaDto>> PedirAsync(
        SessaoAgendada sessao, string? justificativa, PrecondicaoIfMatch? precondicao, params PresencaInformada[]? registros) =>
        RegistrarPresencasCommandHandler.Handle(new(Agenda.Alvo(sessao, precondicao), registros, justificativa),
            new PreparoDasPresencas(Cifrador), Agenda.Travas(),
            new RegistroDasPresencas(new(Agenda.SobTrava(), Agenda.Agenda), Leitura(), Agenda.Agenda, new(Agenda.Unidade)),
            Agenda.Autoria(), CancellationToken.None);

    /// <summary>A unidade define a tolerância de atraso da pessoa candidata na análise da banca.</summary>
    internal void InformarTolerancia(int minutos, DateTimeOffset instante) => Parametros.Definicoes.Add(DefinicaoDosParametrosDaEntrevista.Registrar(
        Agenda.Banca.ProcessoSeletivoId, Agenda.Banca.BancaId, Parametros.Definicoes.LastOrDefault(),
        ParametrosDaEntrevista.Conferir(30, minutos, null, null, null).Value!, CenarioDaAgendaDeTeste.Presidencia, instante));

    internal ToleranciaDaPessoaNaSessao Tolerancias() => new(Agenda.Processos, Agenda.Codecs, Parametros);

    private LeituraParaRegistrarPresencas Leitura() =>
        new(SituacaoDaBanca(), MotivosDaFalta(), Agenda.Agenda, Agenda.Chamadas(), Tolerancias());

    internal LeituraDaSituacaoDaBanca SituacaoDaBanca() => new(Agenda.Configuracoes(),
        new(new LeituraDosCiclosDosItens(Atos, new DeclaracoesDeCicloNovoDasVersoes(Agenda.Processos, Agenda.Codecs))));

    internal MotivosDaFaltaNaChamada MotivosDaFalta() => new(Agenda.Configuracoes(), Motivos);

    internal void PublicarResultado() =>
        Atos.ListarDoProcessoAsync(Agenda.Banca.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([AtoDeResultado()]);

    private static CenarioDaAgendaDeTeste DaPresidencia()
    {
        CenarioDaAgendaDeTeste agenda = new();
        agenda.Conceder(Registrar);
        agenda.EntrarPor(Registrar);
        agenda.PassarOTempoAte(CenarioDaAgendaDeTeste.Inicio);
        return agenda;
    }

    private AtoDoProcesso AtoDeResultado() => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(Guid.CreateVersion7(), Agenda.Banca.ProcessoSeletivoId, CenarioDosProdutosPrevistos.Materia, "Resultado", "5/2027",
            new DateOnly(2027, 2, 3), "Diretor do CEPS", "ceps", "certame-de-teste", Guid.CreateVersion7(), [],
            PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaEtapa(Agenda.Etapa, _resultado),
                PublicacaoDoItemDoEdital.PrimeiroCiclo, contexto: new ContextoDaPublicacao(Agenda.Banca.ChamadaId, Guid.CreateVersion7(), Agenda.Banca.BancaId)),
            AtoCorrigidoId: null, MotivoDaCorrecao: null), CenarioDaAgendaDeTeste.Instante).Value!;

    private MotivoDeDecisaoDoProcesso Motivo(string codigo, SentidoDoMotivo sentido)
    {
        TipoMotivoDeDecisao tipo = Enum.GetValues<TipoMotivoDeDecisao>().First(Agenda.Etapa.Bancas.Single().Tipo.AvaliaODecisao);
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(tipo.Codigo(), codigo, $"Descrição de {codigo}", null, sentido)).Value!;
        return MotivoDeDecisaoDoProcesso.Copiar(Agenda.Banca.ProcessoSeletivoId, LugarDaDecisao.DaEtapa(Agenda.Etapa.Id), origem, 1, "Justificativa interna");
    }
}
