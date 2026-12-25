namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Entities;
using Domain.ProcessosSeletivos.Formularios;
using Domain.Services;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Um formulário que a chamada pede e o prazo em que a pessoa convocada o envia.</summary>
public sealed record FormularioDaChamada(FormularioProcesso Formulario, JanelaDeTempo Prazo);

/// <summary>A versão do edital fixada numa chamada: os bytes congelados e o que se lê deles.</summary>
public sealed record VersaoDaChamada(VersaoConfiguracao Congelada, EnvelopeReidratado Lida)
{
    /// <summary>Dos formulários que a chamada pede, os que têm documento que depende do vínculo ativo de graduação.</summary>
    public IReadOnlyList<FormularioDaChamada> QueDependemDoVinculo(IReadOnlyList<FormularioDaChamada> pedidos)
    {
        IReadOnlyList<CodigoDoFormulario> queCitam = ExigenciasDoVinculoAtivo.FormulariosQueCitam(
            Lida.Configuracao.Exigencias.DocumentosExigidos, pedidos.Select(static f => f.Formulario.Codigo));
        return [.. pedidos.Where(f => queCitam.Contains(f.Formulario.Codigo))];
    }
}

/// <summary>O que decide quais formulários uma chamada pede e até quando: a fase, a versão do edital que ela fixou e o período de envio.</summary>
public sealed record PedidoDaChamada(string FaseChave, Guid VersaoConfiguracaoId, JanelaDeTempo PeriodoDeEnvio)
{
    internal static PedidoDaChamada De(ChamadaPublicadaView chamada) =>
        new(chamada.FaseChave, chamada.VersaoConfiguracaoId, new JanelaDeTempo(chamada.InicioDoEnvio, chamada.FimDoEnvio));

    internal static PedidoDaChamada De(ConvocacaoView convocacao) => new(convocacao.FaseChave, convocacao.VersaoConfiguracaoId,
        new JanelaDeTempo(convocacao.PeriodoDeEnvio.Inicio, convocacao.PeriodoDeEnvio.Fim));
}

/// <summary>Os formulários obrigatórios que uma chamada pede, na versão do edital que ela fixou, cada um com o prazo.</summary>
public sealed record FormulariosDaChamada(PedidoDaChamada Chamada, VersaoDaChamada Versao, IReadOnlyList<FormularioDaChamada> Formularios)
{
    /// <summary>O último instante em que quem foi convocado envia algo: o fim da chamada ou o de um formulário que termine depois.</summary>
    public DateTimeOffset FimDoEnvio() => Formularios.Aggregate(Chamada.PeriodoDeEnvio.Fim!.Value,
        static (fim, pedido) => pedido.Prazo.Fim is { } doFormulario && doFormulario > fim ? doFormulario : fim);

    /// <summary>Se alguém ainda pode enviar no instante: no último instante do prazo ainda se envia, como na conferência do envio.</summary>
    public bool EnvioAberto(DateTimeOffset instante) => instante <= FimDoEnvio();
}

/// <summary>Uma convocação da pessoa, com a versão do edital fixada na chamada e os formulários que ela pede.</summary>
public sealed record ConvocacaoDaPessoa(
    ConvocacaoView Convocacao, VersaoDaChamada Versao, IReadOnlyList<FormularioDaChamada> Formularios)
{
    /// <summary>O que a chamada fixa no preenchimento de um formulário dela.</summary>
    public ConvocacaoDoPreenchimento ParaOPreenchimento() => new(
        Convocacao.Id, Convocacao.VersaoConfiguracaoId, Convocacao.FaseChave,
        new(Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo, Convocacao.GrupoDeVagasDeOrigem.ModalidadeNome));

    /// <summary>A chamada para a qual se verifica o vínculo ativo de graduação da pessoa.</summary>
    public ChamadaDaVerificacao Chamada => new(Convocacao.FaseChave, Convocacao.NumeroDaChamada);

    /// <summary>
    /// O curso pelo qual a pessoa foi convocada, como a versão fixada na chamada o nomeia: a mudança de nome numa versão
    /// posterior não alcança quem já foi convocado.
    /// </summary>
    public string NomeDoCurso()
    {
        Guid oferta = Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId;
        return ContextoDaVersaoFixadaResolver.OfertasDaVersao(Versao.Lida.Configuracao)
            .FirstOrDefault(o => o.OfertaCursoOrigemId == oferta)?.Nome
            ?? throw new InvalidOperationException($"A versão fixada na convocação {Convocacao.Id} não tem a oferta {oferta}.");
    }
}

/// <summary>A inscrição de quem chama e as convocações dela no processo seletivo.</summary>
public sealed record ConvocacoesDaPessoa(Inscricao Inscricao, IReadOnlyList<ConvocacaoDaPessoa> Convocacoes);

/// <summary>Uma convocação de quem chama, com a inscrição dela.</summary>
public sealed record ConvocacaoDeQuemChama(Inscricao Inscricao, ConvocacaoDaPessoa Convocacao);

/// <summary>Qual formulário de qual convocação se pede.</summary>
public sealed record FormularioPedido(Guid ConvocacaoId, string FormularioCodigo);

/// <summary>Um formulário de uma convocação de quem chama.</summary>
public sealed record FormularioDeUmaConvocacao(Inscricao Inscricao, ConvocacaoDaPessoa Convocacao, FormularioDaChamada Pedido)
{
    /// <summary>O estado em que se lê o formulário; depois de gravar, o que a gravação deixou.</summary>
    public RevisaoDoPreenchimentoDaConvocacao Revisao { get; init; } =
        new(Inscricao.Id, Inscricao.Revisao, Convocacao.Convocacao.Id, Pedido.Formulario.Codigo.Valor);

    /// <summary>O vínculo ativo de graduação da pessoa diante dos documentos deste formulário.</summary>
    public VinculoNaConvocacao Vinculo { get; init; } = VinculoNaConvocacao.SemAplicacao;
}
