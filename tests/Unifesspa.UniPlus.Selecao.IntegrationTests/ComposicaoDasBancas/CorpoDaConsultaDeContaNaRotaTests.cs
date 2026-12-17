namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using System.Text;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>
/// As duas rotas da consulta de conta entregam à consulta o leitor do corpo e não consomem o corpo: sem permissão o fluxo
/// da requisição fica sem ler nenhum byte, e com permissão o corpo é lido uma única vez, só quando a consulta o pede.
/// </summary>
public sealed class CorpoDaConsultaDeContaNaRotaTests
{
    private const string CorpoComCpfFicticio = "{\"cpf\":\"52998224725\"}";

    private static readonly Guid Processo = Guid.NewGuid();
    private static readonly Guid Fase = Guid.NewGuid();
    private static readonly Guid Etapa = Guid.NewGuid();
    private static readonly Guid Banca = Guid.NewGuid();

    public static TheoryData<string> Rotas => new() { "fase", "etapa" };

    [Theory(DisplayName = "Sem permissão na banca, nenhuma das rotas lê o corpo e a resposta é a banca não encontrada")]
    [MemberData(nameof(Rotas))]
    public async Task SemPermissao_NaoLeOCorpo(string rota)
    {
        FluxoQueRegistraALeitura corpo = new(Encoding.UTF8.GetBytes(CorpoComCpfFicticio));
        BarramentoDaConsulta barramento = new(permitido: false, corpo);

        IActionResult resposta = await ConsultarAsync(rota, corpo, barramento);

        resposta.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        barramento.Consultas.Should().Be(1);
        corpo.LeiturasFeitas.Should().Be(0);
        corpo.BytesEntregues.Should().Be(0);
    }

    [Theory(DisplayName = "Com permissão na banca, cada rota lê o corpo uma única vez, só quando a consulta o pede")]
    [MemberData(nameof(Rotas))]
    public async Task ComPermissao_LeOCorpoUmaUnicaVez(string rota)
    {
        FluxoQueRegistraALeitura corpo = new(Encoding.UTF8.GetBytes(CorpoComCpfFicticio));
        BarramentoDaConsulta barramento = new(permitido: true, corpo);

        IActionResult resposta = await ConsultarAsync(rota, corpo, barramento);

        resposta.Should().BeOfType<OkObjectResult>();
        barramento.CorpoNoMomentoDoEnvio.Should().Be(0);
        corpo.BytesEntregues.Should().Be(CorpoComCpfFicticio.Length);
        barramento.Corpos.Should().ContainSingle().Which.Should().Be(CorpoComCpfFicticio);
    }

    private static async Task<IActionResult> ConsultarAsync(string rota, FluxoQueRegistraALeitura corpo, BarramentoDaConsulta barramento)
    {
        DefaultHttpContext contexto = new();
        contexto.Request.Body = corpo;
        ConsultaDeContaDaBancaController controller = new(barramento, new MapeadorDe404())
        {
            ControllerContext = new() { HttpContext = contexto },
        };

        return rota == "fase"
            ? await controller.ConsultarNaFase(Processo, Fase, Banca, CancellationToken.None)
            : await controller.ConsultarNaEtapa(Processo, Fase, Etapa, Banca, CancellationToken.None);
    }

    /// <summary>Despacha a consulta como o handler faz: negando sem tocar no corpo ou, com permissão, lendo-o pelo leitor da consulta.</summary>
    private sealed class BarramentoDaConsulta(bool permitido, FluxoQueRegistraALeitura fluxo) : IQueryBus
    {
        public int Consultas { get; private set; }

        public long CorpoNoMomentoDoEnvio { get; private set; }

        public List<string> Corpos { get; } = [];

        public async Task<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken ct = default)
        {
            Consultas++;
            CorpoNoMomentoDoEnvio = fluxo.BytesEntregues;
            ConsultarContaParaDesignacaoQuery consulta = (ConsultarContaParaDesignacaoQuery)(object)query;
            if (!permitido)
            {
                return (TResponse)(object)Result<ContaParaDesignacaoDto>.Failure(ComposicaoDaBancaErrors.ComposicaoNaoEncontrada(consulta.BancaId));
            }

            ReadOnlyMemory<byte> corpo = await consulta.LeitorDoCorpo(ct);
            Corpos.Add(Encoding.UTF8.GetString(corpo.Span));

            return (TResponse)(object)Result<ContaParaDesignacaoDto>.Success(new("conta-da-pessoa", "Maria de Souza", "52998224725"));
        }
    }

    private sealed class MapeadorDe404 : IDomainErrorMapper
    {
        public bool TryGetMapping(string code, out DomainErrorMapping mapping)
        {
            mapping = new(StatusCodes.Status404NotFound, "uniplus.selecao.banca.nao_encontrada", "A banca não foi encontrada");

            return true;
        }

        public string GetProblemTypeUri(string code) => "https://exemplo.invalido/erros/banca-nao-encontrada";
    }

    /// <summary>Entrega os bytes que recebeu e registra quantas leituras e quantos bytes foram pedidos ao fluxo.</summary>
    private sealed class FluxoQueRegistraALeitura(byte[] conteudo) : Stream
    {
        private readonly MemoryStream _origem = new(conteudo);

        public int LeiturasFeitas { get; private set; }

        public long BytesEntregues { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            LeiturasFeitas++;
            int entregues = _origem.Read(buffer.Span);
            BytesEntregues += entregues;

            return ValueTask.FromResult(entregues);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
